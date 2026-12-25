using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace MayBi;

internal static class SetupTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value,string reason){if(!value)throw new Exception(reason);}
        test("Setup: only the known programs that were chosen are asked for, an update asks for none",()=>
        {
            Assert(InstallPrerequisites.FromArguments(["--silent","--launch"]).Length==0,"A quiet update would download something.");
            Assert(InstallPrerequisites.FromArguments(["--silent",InstallPrerequisites.Argument]).Length==0,"A missing value is read as a choice.");
            Assert(InstallPrerequisites.FromArguments([InstallPrerequisites.Argument,"everything,vc,https://example.com/x.exe"]).SequenceEqual([InstallPrerequisites.VisualC,InstallPrerequisites.Everything]),"Something unknown was accepted.");
        });
        test("Setup: a download runs only with the exact company in its signature",()=>
        {
            static X509Certificate2 Of(string name){using var key=RSA.Create(2048);return new CertificateRequest(new X500DistinguishedName(name),key,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1).CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1),DateTimeOffset.UtcNow.AddDays(1));}
            using var right=Of("CN=voidtools PTY LTD, O=voidtools PTY LTD, C=AU");using var longer=Of("CN=x, O=voidtools PTY LTD Fake, C=AU");using var elsewhere=Of("CN=\"O=voidtools PTY LTD\", O=Someone, C=AU");
            Assert(InstallPrerequisites.SignedBy(right,"voidtools PTY LTD"),"The real company was refused.");
            Assert(!InstallPrerequisites.SignedBy(longer,"voidtools PTY LTD")&&!InstallPrerequisites.SignedBy(elsewhere,"voidtools PTY LTD"),"Another company passed.");
        });
        test("Setup: the copy with administrator rights reports its steps to the window",()=>
        {
            var seen=new List<int>();using var steps=new InstallSteps(seen.Add);var reporter=InstallSteps.Reporter([InstallSteps.Argument,steps.Id])!;
            steps.Read();reporter(1);reporter(2);steps.Read();steps.Read();reporter(3);steps.Read();steps.Read();
            Assert(seen.SequenceEqual([2,3]),"Steps: "+string.Join(',',seen));
            Assert(InstallSteps.Reporter(["--silent"])==null&&InstallSteps.Reporter([InstallSteps.Argument,@"..\other"])==null,"A strange name was accepted.");
            InstallSteps.Reporter([InstallSteps.Argument,Guid.NewGuid().ToString("N")])!(2);
        });
    }
}
