using NVorbis.Contracts;
using System;
using System.Collections.Generic;

namespace NVorbis
{
    class Mapping : IMapping
    {
        IMdct _mdct;
        int[] _couplingAngle;
        int[] _couplingMangitude;
        IResidue[] _submapResidue;
        int[][] _submapChannels;    // CMP: 묶음(submap)마다 거기에 든 채널
        IFloor[] _channelFloor;

        public void Init(IPacket packet, int channels, IFloor[] floors, IResidue[] residues, IMdct mdct)
        {
            var submapCount = 1;
            if (packet.ReadBit())
            {
                submapCount += (int)packet.ReadBits(4);
            }

            // square polar mapping
            var couplingSteps = 0;
            if (packet.ReadBit())
            {
                couplingSteps = (int)packet.ReadBits(8) + 1;
            }

            var couplingBits = Utils.ilog(channels - 1);
            _couplingAngle = new int[couplingSteps];
            _couplingMangitude = new int[couplingSteps];
            for (var j = 0; j < couplingSteps; j++)
            {
                var magnitude = (int)packet.ReadBits(couplingBits);
                var angle = (int)packet.ReadBits(couplingBits);
                if (magnitude == angle || magnitude > channels - 1 || angle > channels - 1)
                {
                    throw new System.IO.InvalidDataException("Invalid magnitude or angle in mapping header!");
                }
                _couplingAngle[j] = angle;
                _couplingMangitude[j] = magnitude;
            }

            if (0 != packet.ReadBits(2))
            {
                throw new System.IO.InvalidDataException("Reserved bits not 0 in mapping header.");
            }

            var mux = new int[channels];
            if (submapCount > 1)
            {
                for (var c = 0; c < channels; c++)
                {
                    mux[c] = (int)packet.ReadBits(4);
                    if (mux[c] > submapCount)
                    {
                        throw new System.IO.InvalidDataException("Invalid channel mux submap index in mapping header!");
                    }
                }
            }

            var submapFloor = new IFloor[submapCount];
            _submapResidue = new IResidue[submapCount];
            for (var j = 0; j < submapCount; j++)
            {
                packet.SkipBits(8); // unused placeholder
                var floorNum = (int)packet.ReadBits(8);
                if (floorNum >= floors.Length)
                {
                    throw new System.IO.InvalidDataException("Invalid floor number in mapping header!");
                }
                var residueNum = (int)packet.ReadBits(8);
                if (residueNum >= residues.Length)
                {
                    throw new System.IO.InvalidDataException("Invalid residue number in mapping header!");
                }

                submapFloor[j] = floors[floorNum];
                _submapResidue[j] = residues[residueNum];
            }

            _channelFloor = new IFloor[channels];
            for (var c = 0; c < channels; c++)
            {
                _channelFloor[c] = submapFloor[mux[c]];
            }

            _submapChannels = new int[submapCount][];
            for (var j = 0; j < submapCount; j++)
            {
                var submapChannels = new List<int>();
                for (var c = 0; c < channels; c++)
                {
                    if (mux[c] == j) submapChannels.Add(c);
                }
                _submapChannels[j] = submapChannels.ToArray();
            }

            _mdct = mdct;
        }

        public void DecodePacket(IPacket packet, int blockSize, int channels, float[][] buffer)
        {
            var halfBlockSize = blockSize >> 1;

            // read the noise floor data
            var floorData = new IFloorData[_channelFloor.Length];
            for (var i = 0; i < _channelFloor.Length; i++)
            {
                floorData[i] = _channelFloor[i].Unpack(packet, blockSize, i);

                // pre-clear the residue buffers
                Array.Clear(buffer[i], 0, halfBlockSize);
            }

            // make sure we handle no-energy channels correctly given the couplings..
            for (var i = 0; i < _couplingAngle.Length; i++)
            {
                if (floorData[_couplingAngle[i]].ExecuteChannel || floorData[_couplingMangitude[i]].ExecuteChannel)
                {
                    floorData[_couplingAngle[i]].ForceEnergy = true;
                    floorData[_couplingMangitude[i]].ForceEnergy = true;
                }
            }

            // decode the submaps into the residue buffer
            // CMP: 원본은 묶음마다 모든 채널을 풀고, 다른 묶음의 채널을 소리가 없는 것으로 표시해 5.1이 깨졌다. 그 묶음의 채널만 넘긴다
            for (var i = 0; i < _submapResidue.Length; i++)
            {
                var submapChannels = _submapChannels[i];
                var submapBuffer = new float[submapChannels.Length][];
                var noExecuteChannel = new bool[submapChannels.Length];
                for (var j = 0; j < submapChannels.Length; j++)
                {
                    submapBuffer[j] = buffer[submapChannels[j]];
                    noExecuteChannel[j] = !floorData[submapChannels[j]].ExecuteChannel;
                }

                _submapResidue[i].Decode(packet, noExecuteChannel, blockSize, submapBuffer);
            }

            // inverse coupling
            for (var i = _couplingAngle.Length - 1; i >= 0; i--)
            {
                if (floorData[_couplingAngle[i]].ExecuteChannel || floorData[_couplingMangitude[i]].ExecuteChannel)
                {
                    var magnitude = buffer[_couplingMangitude[i]];
                    var angle = buffer[_couplingAngle[i]];

                    // we only have to do the first half; MDCT ignores the last half
                    for (var j = 0; j < halfBlockSize; j++)
                    {
                        float newM, newA;

                        var oldM = magnitude[j];
                        var oldA = angle[j];
                        if (oldM > 0)
                        {
                            if (oldA > 0)
                            {
                                newM = oldM;
                                newA = oldM - oldA;
                            }
                            else
                            {
                                newA = oldM;
                                newM = oldM + oldA;
                            }
                        }
                        else
                        {
                            if (oldA > 0)
                            {
                                newM = oldM;
                                newA = oldM + oldA;
                            }
                            else
                            {
                                newA = oldM;
                                newM = oldM - oldA;
                            }
                        }

                        magnitude[j] = newM;
                        angle[j] = newA;
                    }
                }
            }

            // apply floor / dot product / MDCT (only run if we have sound energy in that channel)
            for (var c = 0; c < _channelFloor.Length; c++)
            {
                if (floorData[c].ExecuteChannel)
                {
                    _channelFloor[c].Apply(floorData[c], blockSize, buffer[c]);
                    _mdct.Reverse(buffer[c], blockSize);
                }
                else
                {
                    // since we aren't doing the IMDCT, we have to explicitly clear the block
                    // CMP: 원본은 뒤쪽 절반만 지웠다. 한데 섞여 풀린 채널이면 앞쪽에도 값이 남아 있어 잡음이 된다
                    Array.Clear(buffer[c], 0, blockSize);
                }
            }
        }
    }
}
