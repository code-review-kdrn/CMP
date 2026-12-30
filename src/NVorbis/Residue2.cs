using NVorbis.Contracts;
using System;

namespace NVorbis
{
    // all channels in one pass, interleaved
    class Residue2 : Residue0
    {
        public override void Decode(IPacket packet, bool[] doNotDecodeChannel, int blockSize, float[][] buffer)
        {
            // since we're doing all channels in a single pass, the block size has to be multiplied.
            // otherwise this is just a pass-through call
            // CMP: 채널의 수는 곡 전체가 아니라 이 묶음에 든 것으로 센다. 하나라도 소리가 있으면 모두 섞여 들어 있다
            if (Array.IndexOf(doNotDecodeChannel, false) != -1)
            {
                DecodePasses(packet, 1, blockSize * buffer.Length, buffer);
            }
        }

        protected override bool WriteVectors(ICodebook codebook, IPacket packet, float[][] residue, int channel, int offset, int partitionSize)
        {
            var chPtr = 0;

            offset /= residue.Length;
            for (int c = 0; c < partitionSize;)
            {
                var entry = codebook.DecodeScalar(packet);
                if (entry == -1)
                {
                    return true;
                }
                for (var d = 0; d < codebook.Dimensions; d++, c++)
                {
                    residue[chPtr][offset] += codebook[entry, d];
                    if (++chPtr == residue.Length)
                    {
                        chPtr = 0;
                        offset++;
                    }
                }
            }

            return false;
        }
    }
}
