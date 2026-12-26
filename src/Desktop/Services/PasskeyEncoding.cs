using System;
using System.IO;
using System.Linq;

namespace Switcher
{
    internal static class PasskeyEncoding
    {
        // Accept the canonical ES256 COSE_Key and convert to a Windows BCRYPT_ECCKEY_BLOB.
        public static byte[] PublicKey(byte[] data)
        {
            byte[] prefix={0xa5,1,2,3,0x26,0x20,1,0x21,0x58,32};
            if(data.Length<77 || !prefix.SequenceEqual(data.Take(10)) ||
                data[42]!=0x22 || data[43]!=0x58 || data[44]!=32)
                throw new InvalidDataException("Use a compatible ES256 passkey.");
            byte[] header={0x45,0x43,0x53,0x31,32,0,0,0};
            return header.Concat(data.Skip(10).Take(32)).Concat(data.Skip(45).Take(32)).ToArray();
        }

        public static byte[] Signature(byte[] data)
        {
            var raw=new byte[64];
            if(data.Length<8 || data[0]!=0x30 || data[1]!=data.Length-2) throw new InvalidDataException();
            int p=2;
            for(int i=0;i<2;i++)
            {
                if(p+2>=data.Length || data[p++]!=2) throw new InvalidDataException();
                int size=data[p++];
                if(size<1 || size>33 || size+p>data.Length || data[p]>=128) throw new InvalidDataException();
                if(size==33 && data[p++]!=0) throw new InvalidDataException();
                size=Math.Min(32,size);
                Array.Copy(data,p,raw,(i+1)*32-size,size);
                p+=size;
            }
            if(p!=data.Length) throw new InvalidDataException();
            return raw;
        }
    }
}
