using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using Ozeki.Common;
using Ozeki.VoIP;
using SIPManagementNewMVVM.Model.DataModel;

namespace SIPManagementNewMVVM.Model.DataHandel
{
    static class Export
    {
        public const string RedactedSecret = "[REDACTED]";
        public static List<int> CodesNow = new List<int>();
        public static object OBJ = new object();
        public static object OBJ1 = new object();

        public static string FormatAccountLine(SIPAccount accountModel, bool trimProxy = false)
        {
            string proxy = trimProxy ? accountModel.OutboundProxy?.Trim() : accountModel.OutboundProxy;
            return $"{accountModel.DomainServerHost}|{accountModel.DisplayName}|{accountModel.RegisterName}|{accountModel.UserName}|{RedactedSecret}|{proxy}";
        }

        public static void ExportAccount(SIPAccount accountModel, string DictName, int statusCode)
        {
            lock (OBJ)
            {
                Directory.CreateDirectory($"./{DictName}");
                using (StreamWriter writer = new StreamWriter($"./{DictName}/account_{statusCode}.txt", true))
                {
                    writer.Write(FormatAccountLine(accountModel));
                }

            }
        }
        public static void ExportCall(SIPAccount accountModel , string DictName , int statusCode , NumberModel number , string reason)
        {
            lock (OBJ1)
            {
                Directory.CreateDirectory($"./{DictName}");
                using (StreamWriter writer = new StreamWriter($"./{DictName}/call_{number.PhoneNumber.Trim()}_{statusCode.ToString().Trim()}.txt", true))
                {
                    string AccountLine = $"{FormatAccountLine(accountModel, trimProxy: true)}|{number.AccountModel.state}|{number.PhoneNumber}|{statusCode}:{reason}\n";

                    writer.Write(AccountLine);
                }

            }
        }
        public static void ExportAttend(ICall numberFrom , ICall numberTo , SIPAccount accountModel) 
        {
            lock (OBJ)
            {
                Directory.CreateDirectory("./transfer_calls");
                string AccountLine = $"{FormatAccountLine(accountModel)}|{numberFrom.DialInfo.Dialed}:{numberTo.DialInfo.Dialed}:Attend\n";
                File.AppendAllText($"./transfer_calls/{numberFrom.DialInfo.Dialed}_{numberTo.DialInfo.Dialed}_Attend.txt", AccountLine);
            }

        }
        public static void ExportBlind(ICall number , string phoneNumber , SIPAccount accountModel)
        {
            lock(OBJ)
            {
                Directory.CreateDirectory("./transfer_calls");
                string AccountLine = $"{FormatAccountLine(accountModel)}|{number.DialInfo.Dialed}:{phoneNumber}:Blind\n";
                File.AppendAllText($"./transfer_calls/{number.DialInfo.Dialed}_{phoneNumber}_Blind.txt", AccountLine);
            }

        }
    }
}
