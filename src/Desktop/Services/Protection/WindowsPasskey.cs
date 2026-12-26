using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Collections.Generic;

namespace Switcher
{
    public sealed class Passkey
    {
        public string Label;
        public byte[] Credential;
        public byte[] PublicKey;
        public override string ToString() { return Label; }
    }

    // Version-one structures from Microsoft webauthn.h, Windows x64.
    internal static class WindowsPasskey
    {
        const string Domain="tymra.aymanashraf.me";
        const string Library="webauthn.dll";
        [StructLayout(LayoutKind.Sequential)]
        struct RelyingParty { public int Version; public IntPtr Id,Name,Icon; }
        [StructLayout(LayoutKind.Sequential)]
        struct Subject { public int Version,Size; public IntPtr Bytes,Name,Icon,Display; }
        [StructLayout(LayoutKind.Sequential)]
        struct Blob { public int Size; public IntPtr Bytes; }
        [StructLayout(LayoutKind.Sequential)]
        struct Client { public int Version,Size; public IntPtr Bytes,Type; }
        [StructLayout(LayoutKind.Sequential)]
        struct Algorithm { public int Version; public IntPtr Type; public int Code; }
        [StructLayout(LayoutKind.Sequential)]
        struct Registration
        {
            public int Version,Timeout;
            public Blob Credentials,Extensions;
            public int Attachment,Resident,Verify,Attestation,Flags;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Request
        {
            public int Version,Timeout;
            public Blob Credentials,Extensions;
            public int Attachment,Verify,Flags;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Attestation { public int Version; public IntPtr Format; public Blob Authenticator; }
        [StructLayout(LayoutKind.Sequential)]
        struct Assertion
        {
            public int Version,Length;
            public IntPtr Authenticator;
            public Blob Signature;
            public Client Credential;
            public Blob User;
        }
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Library)]
        static extern int WebAuthNAuthenticatorMakeCredential(IntPtr hwnd,ref RelyingParty rp,ref Subject user,
            ref Blob algorithms,ref Client client,ref Registration options,out IntPtr attestation);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Library)]
        static extern int WebAuthNAuthenticatorGetAssertion(IntPtr hwnd,IntPtr id,ref Client client,
            ref Request options,out IntPtr assertion);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Library)]
        static extern void WebAuthNFreeCredentialAttestation(IntPtr value);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Library)]
        static extern void WebAuthNFreeAssertion(IntPtr value);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Library)]
        static extern uint WebAuthNGetApiVersionNumber();

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Library)]
        static extern int WebAuthNIsUserVerifyingPlatformAuthenticatorAvailable(out int available);

        internal static bool HasPlatformKey()
        {
            int available;
            return Available && WebAuthNIsUserVerifyingPlatformAuthenticatorAvailable(out available)==0 && available!=0;
        }

        public static bool Available
        {
            get
            {
                try { return WebAuthNGetApiVersionNumber()>0; }
                catch(DllNotFoundException) { return false; }
                catch(EntryPointNotFoundException) { return false; }
            }
        }

        sealed class Memory : IDisposable
        {
            readonly List<IntPtr> pointers=new List<IntPtr>();
            internal IntPtr Bytes(byte[] data)
            {
                var p=Marshal.AllocHGlobal(data.Length);
                pointers.Add(p);
                Marshal.Copy(data,0,p,data.Length);
                return p;
            }
            internal IntPtr Text(string s) { return Bytes(Encoding.Unicode.GetBytes(s+"\0")); }
            public void Dispose() { foreach(var p in pointers) Marshal.FreeHGlobal(p); }
        }

        static byte[] Read(IntPtr p,int n)
        {
            if(n<=0 || n>65536 || p==IntPtr.Zero) throw new InvalidDataException("Invalid authenticator response.");
            var value=new byte[n];
            Marshal.Copy(p,value,0,n);
            return value;
        }
        static byte[] ClientData(string type)
        {
            string challenge=Convert.ToBase64String(Sodium.Random(32)).TrimEnd('=').Replace('+','-').Replace('/','_');
            return Encoding.UTF8.GetBytes("{\"type\":\"webauthn."+type+"\",\"challenge\":\""+challenge+
                "\",\"origin\":\"https://"+Domain+"\"}");
        }
        static void Check(byte[] data)
        {
            using(var hash=SHA256.Create())
                if(data.Length<37 || (data[32]&5)!=5 || !hash.ComputeHash(Encoding.UTF8.GetBytes(Domain)).SequenceEqual(data.Take(32)))
                    throw new CryptographicException("Authenticator did not verify this request.");
        }
        internal static Passkey Register(IntPtr hwnd,string label)
        {
            var json=ClientData("create");
            using(var m=new Memory())
            {
                var rp=new RelyingParty {Version=1,Id=m.Text(Domain),Name=m.Text("Tymra")};
                var user=new Subject {Version=1,Size=32,Bytes=m.Bytes(Sodium.Random(32)),
                    Name=m.Text("Tymra-"+Guid.NewGuid().ToString("N")),Display=m.Text(label)};
                var alg=new Algorithm {Version=1,Type=m.Text("public-key"),Code=-7};
                var algorithms=new Blob {Size=1,Bytes=m.Bytes(new byte[Marshal.SizeOf(alg)])};
                Marshal.StructureToPtr(alg,algorithms.Bytes,false);
                var client=new Client {Version=1,Size=json.Length,Bytes=m.Bytes(json),Type=m.Text("SHA-256")};
                var options=new Registration {Version=1,Timeout=90000,Resident=1,Verify=1,Attestation=1};
                IntPtr result;
                Marshal.ThrowExceptionForHR(WebAuthNAuthenticatorMakeCredential(hwnd,ref rp,ref user,ref algorithms,
                    ref client,ref options,out result));
                try
                {
                    var info=(Attestation)Marshal.PtrToStructure(result,typeof(Attestation));
                    var auth=Read(info.Authenticator.Bytes,info.Authenticator.Size);
                    Check(auth);
                    if(auth.Length<56 || (auth[32]&64)==0) throw new InvalidDataException("Missing credential.");
                    int length=auth[53]*256+auth[54];
                    if(length<1 || length>1024) throw new InvalidDataException("Unsupported credential.");
                    var key=PasskeyEncoding.PublicKey(auth.Skip(55+length).ToArray());
                    return new Passkey {Label=label,PublicKey=key,Credential=auth.Skip(55).Take(length).ToArray()};
                }
                finally { WebAuthNFreeCredentialAttestation(result); }
            }
        }

        internal static bool Verify(IntPtr hwnd,Passkey[] keys)
        {
            if(keys.Length==0 || keys.Length>16) return false;
            using(var m=new Memory())
            {
                var json=ClientData("get");
                var client=new Client {Version=1,Size=json.Length,Bytes=m.Bytes(json),Type=m.Text("SHA-256")};
                var options=new Request {Version=1,Timeout=90000,Verify=1};
                int width=Marshal.SizeOf(typeof(Client));
                options.Credentials=new Blob {Size=keys.Length,Bytes=m.Bytes(new byte[width*keys.Length])};
                for(int i=0;i<keys.Length;i++)
                {
                    var id=keys[i].Credential;
                    var allow=new Client {Version=1,Size=id.Length,Bytes=m.Bytes(id),Type=m.Text("public-key")};
                    Marshal.StructureToPtr(allow,IntPtr.Add(options.Credentials.Bytes,width*i),false);
                }
                IntPtr p;
                Marshal.ThrowExceptionForHR(WebAuthNAuthenticatorGetAssertion(hwnd,m.Text(Domain),ref client,ref options,out p));
                try
                {
                    var result=(Assertion)Marshal.PtrToStructure(p,typeof(Assertion));
                    var bytes=Read(result.Authenticator,result.Length);
                    Check(bytes);
                    var id=Read(result.Credential.Bytes,result.Credential.Size);
                    var selected=keys.Single(x=>x.Credential.SequenceEqual(id));
                    var signature=PasskeyEncoding.Signature(Read(result.Signature.Bytes,result.Signature.Size));
                    using(var hash=SHA256.Create())
                    using(var key=CngKey.Import(selected.PublicKey,CngKeyBlobFormat.EccPublicBlob))
                    using(var verifier=new ECDsaCng(key))
                        return verifier.VerifyHash(hash.ComputeHash(bytes.Concat(hash.ComputeHash(json)).ToArray()),signature);
                }
                finally { WebAuthNFreeAssertion(p); }
            }
        }
    }
}
