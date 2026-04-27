using Microsoft.Maui.Graphics;
#if ANDROID
using Android.OS;
#endif

namespace SmsInjector
{
    public partial class MainPage : ContentPage
    {
        public MainPage() => InitializeComponent();

        private void OnInjectClicked(object sender, EventArgs e)
        {
            string senderName = txtSender?.Text?.Trim() ?? "";
            string messageBody = txtMessage?.Text?.Trim() ?? "";

            if (string.IsNullOrEmpty(senderName) || string.IsNullOrEmpty(messageBody)) return;

            long timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            // ডাটাবেস পাথ (অধিকাংশ ডিভাইসে এটাই থাকে)
            string db = "/data/user_de/0/com.android.providers.telephony/databases/mmssms.db";

            try
            {
#if ANDROID
                // STEP 1: এড্রেস রেজিস্টার করা
                RunRoot($"sqlite3 {db} \"INSERT OR IGNORE INTO canonical_addresses (address) VALUES ('{senderName}');\"");

                // STEP 2: থ্রেড জেনারেট করা (যাতে Unknown না দেখায়)
                RunRoot($"sqlite3 {db} \"INSERT OR IGNORE INTO threads (date, message_count, recipient_ids, read) VALUES ({timestamp}, 1, (SELECT _id FROM canonical_addresses WHERE address='{senderName}'), 1);\"");

                // STEP 3: মেইন এসএমএস ইনজেকশন (সব ভ্যালিডেশন বাইপাস করার জন্য status -1 এবং service_center ব্যবহার)
                string smsSql = $"INSERT INTO sms (address, body, date, read, type, status, thread_id, service_center) VALUES " +
                                $"('{senderName}', '{messageBody}', {timestamp}, 1, 1, -1, (SELECT _id FROM threads ORDER BY _id DESC LIMIT 1), '+8801700000000');";
                RunRoot($"sqlite3 {db} \"{smsSql}\"");

                // STEP 4: সিস্টেম নোটিফিকেশন বাইপাস এবং রিফ্রেশ
                RunRoot("am broadcast -a android.provider.Telephony.SMS_RECEIVED");
                RunRoot("content update --uri content://sms/inbox --bind read:b:1"); // সব মেসেজ রিড হিসেবে মার্ক করা
                RunRoot("killall android.process.acore"); // কন্টাক্ট এবং মেসেজ স্টোরেজ ফোর্স রিফ্রেশ
#endif

                lblStatus.Text = "SYSTEM BYPASSED: Message Injected!";
                lblStatus.TextColor = Colors.Lime;
            }
            catch (Exception ex) { lblStatus.Text = "FAIL: " + ex.Message; }
        }

        private void RunRoot(string command)
        {
#if ANDROID
            // সরাসরি সু-শেল ব্যবহার করে কমান্ড এক্সিকিউট
            Java.Lang.Runtime.GetRuntime()?.Exec(new string[] { "su", "-c", command });
#endif
        }
    }
}