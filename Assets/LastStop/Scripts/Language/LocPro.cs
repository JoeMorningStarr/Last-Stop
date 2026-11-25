using System.Collections.Generic;

// Arabic for the newer UI (feature/pro-ui: title screen, menus, chapter cards, loading screen, How to Play, credits,
// hazards and the reaction game). Same rule as Loc.cs: the English text is the key, the Arabic is plain text
// (Loc shapes it for display). The team's table (Loc.cs) is checked first, so nothing here overrides it.
// Names follow the gameplay's current Arabic names (كريم، المدرب سالم، شاهين، ضرغام، نادر).
public static class LocPro
{
    public static readonly Dictionary<string, string> Ar = Build(new string[,]
    {
        // title and menus
        { "LAST STOP", "آخر محطة" },
        { "A BOXER FROM THE OLD NEIGHBOURHOOD", "ملاكم من الحي القديم" },
        { "CREDITS", "فريق العمل" },
        { "UNLIMITED HEALTH", "صحة غير محدودة" },
        { "Arrows / D-pad / stick to choose      Enter / Cross to select", "الأسهم أو الذراع للتنقل      Enter أو Cross للاختيار" },

        // chapter cards and the loading screen
        { "CHAPTER 0", "الفصل التمهيدي" },
        { "CHAPTER 1", "الفصل الأول" },
        { "CHAPTER 2", "الفصل الثاني" },
        { "CHAPTER 3", "الفصل الثالث" },
        { "TRAINING", "التدريب" },
        { "THE OLD MARKET", "السوق القديم" },
        { "THE WORKSHOP", "الورشة" },
        { "THE STATION", "المحطة" },
        { "Coach Salim's gym  ·  Evening", "صالة المدرب سالم  ·  مساءً" },
        { "Shaheen's territory  ·  Night", "منطقة شاهين  ·  ليلاً" },
        { "Dirgham's chop shop  ·  Late night", "ورشة ضرغام  ·  آخر الليل" },
        { "Nader's last stop  ·  Midnight", "آخر محطة لنادر  ·  منتصف الليل" },
        { "TIP", "نصيحة" },
        { "Loading...", "جارٍ التحميل..." },
        { "Press Block just before an enemy's punch lands to stun them and gain energy.", "اضغط الصد قبل أن تصلك لكمة الخصم بلحظة، فتربكه وتكسب طاقة." },
        { "Fill the bar by landing hits, taking hits and parrying. Then press Special for a punch that hits everyone around you.", "املأ الشريط بضرباتك والضربات التي تتلقاها والصد، ثم اضغط الخاصة للكمة تصيب كل من حولك." },
        { "Collect them from crates and secret areas. Use them any time with their buttons.", "اجمعها من الصناديق والأماكن السرية، واستخدمها في أي وقت بأزرارها." },
        { "Too low to jump? Get down and go under the bar.", "المكان منخفض للقفز؟ انخفض ومُرّ من تحت العارضة." },
        { "Walk up to a blue lantern post and press Place checkpoint. If you are knocked out, CONTINUE starts you there.", "اقترب من عمود الفانوس الأزرق واضغط وضع نقطة حفظ. إذا سقطت، يعيدك زر متابعة إليها." },
        { "Do not stand there. Dodge to slip away.", "لا تقف مكانك. راوغ لتفلت." },

        // combo ratings
        { "NICE!", "حلو!" },
        { "GREAT!", "رائع!" },
        { "BRUTAL!", "قوي جداً!" },
        { "LEGENDARY!", "أسطوري!" },

        // How to Play
        { "BEFORE THE FIRST FIGHT", "قبل أول قتال" },
        { "Parry", "الصد المضاد" },
        { "Special (blue bar)", "الضربة الخاصة (الشريط الأزرق)" },
        { "Medkit and power-up", "الإسعاف والتقوية" },
        { "Combo", "سلسلة ضربات" },
        { "Jump", "قفز" },
        { "Crouch", "انخفاض" },
        { "Use power-up", "استخدام التقوية" },
        { "Special", "الضربة الخاصة" },
        { "Pause", "إيقاف مؤقت" },

        // areas
        { "LOST AND FOUND", "المفقودات" },
        { "THE CARPET SELLER'S YARD", "ساحة بائع السجاد" },
        { "THE SPICE STORE", "محل التوابل" },

        // hazards
        { "A robot arm!  Hold CROUCH to duck under it", "ذراع آلية!  اضغط مطولاً على الانخفاض لتمر من تحتها" },
        { "Hydraulic press!  Run through while it is up", "مكبس هيدروليكي!  اجرِ من تحته وهو مرفوع" },
        { "A conveyor belt!  JUMP over the loads", "سير ناقل!  اقفز فوق الحمولة" },
        { "Watch the traffic!  Wait for it to pass", "انتبه للسيارات!  انتظر حتى تمر" },
        { "Automatic gates!  Get through while they are open", "بوابات آلية!  مُرّ وهي مفتوحة" },
        { "Live wires!  Cross when the sparks stop", "أسلاك مكهربة!  اعبر عندما تتوقف الشرارات" },

        // the boss reaction game
        { "MISSED", "فاتتك!" },
        { "COUNTERED", "رددتها!" },
        { "PRESS IN ORDER", "اضغط بالترتيب" },

        // controller buttons
        { "Square", "مربع" },
        { "Cross", "إكس" },
        { "Circle", "دائرة" },
        { "Triangle", "مثلث" },

        // credits (names and licences stay in Latin letters inside the Arabic lines)
        { "DEVELOPMENT TEAM", "فريق التطوير" },
        { "Youssef Wael  ·  Yahya Hallak  ·  Hamza Tabbara  ·  Adel Ugur  ·  Mohamad Hijazi", "يوسف وائل  ·  يحيى حلاق  ·  حمزة طبارة  ·  عادل أوغور  ·  محمد حجازي" },
        { "CHARACTERS AND ANIMATION", "الشخصيات والحركة" },
        { "Mixamo character animations  ·  Kevin Iglesias", "حركات الشخصيات من Mixamo  ·  Kevin Iglesias" },
        { "ENVIRONMENT", "البيئة" },
        { "Kenney City Kit, Building Kit (CC0)  ·  Quaternius Modular Streets (CC0)  ·  Poly Haven props (CC0)  ·  ambientCG textures (CC0)", "مجسمات Kenney City Kit و Building Kit (CC0)  ·  شوارع Quaternius (CC0)  ·  أغراض Poly Haven (CC0)  ·  خامات ambientCG (CC0)" },
        { "SOUND", "الصوت" },
        { "Kenney Impact, RPG, Interface and Music Jingles (CC0)  ·  \"Free Crowd Cheering Sounds\" by Gregor Quendel (CC-BY 4.0)  ·  Music: \"Arabesque\" by brainiac256 (CC-BY 3.0), \"(Cinematic) Arabian Princess\" by Clement Panchout (CC-BY 4.0)",
          "مؤثرات Kenney (CC0)  ·  أصوات الجمهور من Gregor Quendel (CC-BY 4.0)  ·  الموسيقى: Arabesque من brainiac256 (CC-BY 3.0) و Arabian Princess من Clement Panchout (CC-BY 4.0)" },
        { "FONTS", "الخطوط" },
        { "Barlow and Barlow Condensed (SIL Open Font License)  ·  DejaVu Sans", "خطوط Barlow و Barlow Condensed (رخصة SIL المفتوحة)  ·  DejaVu Sans" },
    });

    static Dictionary<string, string> Build(string[,] pairs)
    {
        var d = new Dictionary<string, string>();
        for (int i = 0; i < pairs.GetLength(0); i++) d[pairs[i, 0]] = pairs[i, 1];
        return d;
    }
}
