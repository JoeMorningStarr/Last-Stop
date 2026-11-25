using System.Collections.Generic;

// Game text in English or Arabic (Settings > General > Language).
// English text is the key; T() returns the Arabic version, already shaped for display, when Arabic is chosen.
// F() fills a template like "Press {0}" first and shapes after, so key names stay readable inside Arabic lines.
public static class Loc
{
    public static bool Arabic { get { return Controls.Language == 1; } }

    // English text that had no Arabic yet while playing in Arabic (read by the test tools to find gaps)
    public static readonly HashSet<string> Missing = new HashSet<string>();

    // the team's table first, then the newer UI table (LocPro.cs)
    static bool Lookup(string en, out string ar)
    {
        if (Ar.TryGetValue(en, out ar) || LocPro.Ar.TryGetValue(en, out ar)) return true;
        if (Arabic && en.Length > 1 && System.Text.RegularExpressions.Regex.IsMatch(en, "[A-Za-z]{2}")) Missing.Add(en);
        return false;
    }

    public static string T(string en)
    {
        if (!Arabic || string.IsNullOrEmpty(en)) return en;
        string ar;
        return Lookup(en, out ar) ? ArabicText.Shape(ar) : en;
    }

    public static string F(string enFormat, params object[] args)
    {
        if (!Arabic) return string.Format(enFormat, args);
        string fmt;
        if (!Lookup(enFormat, out fmt)) fmt = enFormat;
        for (int i = 0; i < args.Length; i++)
        {
            var s = args[i] as string; string ar;
            if (s != null && (Ar.TryGetValue(s, out ar) || LocPro.Ar.TryGetValue(s, out ar))) args[i] = ar;
        }
        return ArabicText.Shape(string.Format(fmt, args));
    }

    // built from a table so a key written twice can never stop the game (the later one wins)
    static Dictionary<string, string> Build(string[,] pairs)
    {
        var d = new Dictionary<string, string>();
        for (int i = 0; i < pairs.GetLength(0); i++) d[pairs[i, 0]] = pairs[i, 1];
        return d;
    }

    static readonly Dictionary<string, string> Ar = Build(new string[,]
    {
        // main menu, pause, end
        { "CHAPTER 1  -  THE OLD MARKET", "الفصل الأول  -  السوق القديم" },
        { "PRESS ANY BUTTON", "اضغط أي زر" },
        { "START GAME", "ابدأ اللعب" },
        { "SETTINGS", "الإعدادات" },
        { "EXIT", "خروج" },
        { "Arrows / D-pad / stick to choose      Enter / Cross to select", "الأسهم أو الذراع للتنقل      Enter أو Cross للاختيار" },
        { "PAUSED", "إيقاف مؤقت" },
        { "RESUME", "متابعة" },
        { "RESTART STAGE", "إعادة المرحلة" },
        { "RESTART", "إعادة" },
        { "MAIN MENU", "القائمة الرئيسية" },
        { "CHAPTER SELECT", "اختيار الفصول" },
        { "THE MARKET", "السوق" },
        { "THE WORKSHOP", "الورشة" },
        { "THE STATION", "المحطة" },
        { "CHEATS", "الغش" },
        { "FIRST FIGHT", "المواجهة الأولى" },
        { "SECOND FIGHT", "المواجهة الثانية" },
        { "THIRD FIGHT", "المواجهة الثالثة" },
        { "BOSS FIGHT", "مواجهة الزعيم" },
        { "UNLIMITED HEALTH ON", "صحة لا نهائية  مفعّلة" },
        { "UNLIMITED HEALTH OFF", "صحة لا نهائية  متوقفة" },
        { "HEAL / REVIVE PLAYERS", "علاج وإحياء اللاعبين" },
        { "RESTOCK SUPPLIES AND SPECIAL", "ملء الأدوات والطاقة الخاصة" },
        { "DEFEAT ALL ENEMIES", "هزيمة كل الأعداء" },
        { "RANK", "التقييم" },
        { "TIME", "الوقت" },
        { "ENEMIES DEFEATED", "الأعداء المهزومون" },
        { "BEST COMBO", "أفضل كومبو" },
        { "DAMAGE TAKEN", "الضرر المتلقّى" },
        { "PARRIES", "الصد المثالي" },
        { "SECRETS", "الأسرار" },
        { "SHOULDER VIEW", "كاميرا خلف الشخصية" },
        { "ARCADE VIEW", "الكاميرا الواسعة" },
        { "Shoulder view", "خلف الشخصية" },
        { "Arcade view", "الرؤية الواسعة" },
        { "Shoulder view: use the mouse or right stick to look around. Switch views with the Camera button.",
          "كاميرا خلف الشخصية. حرّك الفأرة أو العصا اليمنى لتغيير الاتجاه، واستخدم زر الكاميرا للتبديل." },
        { "MARKET CLEARED", "تم تحرير السوق" },
        { "KNOCKED OUT", "سقطت بالضربة القاضية" },
        { "SCORE  {0}", "النقاط  {0}" },
        { "Time  {0}:{1:00}     Enemies  {2}     Best combo  x{3}     Damage taken  {4}     Parries  {5}     Secrets  {6}/{7}",
          "الوقت  {0}:{1:00}     الأعداء  {2}     أفضل سلسلة  {3}\nالضرر  {4}     الصد المثالي  {5}     الأسرار  {6}/{7}" },

        // HUD
        { "BOXER", "الملاكم" },
        { "KARIM", "كريم" },
        { "THE BOXER", "الملاكم" },
        { "SHAHEEN  -  MARKET BOSS", "شاهين  -  زعيم السوق" },
        { "SPECIAL", "الخاصة" },
        { "SCORE", "النقاط" },
        { "COMBO", "سلسلة" },
        { "MARKET BOSS", "زعيم السوق" },
        { "GO  >>", "تقدم  <<" },
        { "READY!  press  {0} / {1}", "جاهزة!  اضغط  {0} / {1}" },
        { "Controller: {0}   |   {1} / {2}: pause & settings", "اليد: {0}   |   {1} / {2}: إيقاف وإعدادات" },
        { "PROJECT SETUP IS OUT OF DATE  -  stop Play and use the menu  Last Stop > Build Scene",
          "إعداد المشروع قديم  -  أوقف اللعب واستخدم القائمة  Last Stop > Build Scene" },
        { "ACHIEVEMENT UNLOCKED", "إنجاز جديد" },

        // gameplay messages
        { "PARRY!", "صد مثالي!" },
        { "CONTROLLER: {0}", "اليد: {0}" },
        { "Blocked!  Jump over it:  SPACE  /  Cross", "الطريق مسدود!  اقفز فوقه:  SPACE  /  Cross" },
        { "Too low!  Crouch under it:  hold CTRL  /  L2", "منخفض جدا!  انحن تحته:  اضغط CTRL  /  L2" },
        { "SECRET FOUND  +500", "وجدت مكانا سريا  +500" },
        { "AREA CLEAR", "المنطقة آمنة" },
        { "POWER PUNCH!", "ضربة القوة!" },
        { "SHAHEEN IS ENRAGED!", "شاهين غاضب!" },
        { "MARKET GATE", "بوابة السوق" },
        { "FOUNTAIN SQUARE", "ساحة النافورة" },
        { "CARPET YARD", "ساحة السجاد" },
        { "SPECIAL NOT READY - fill the blue bar by landing hits", "الضربة الخاصة غير جاهزة - املأ الشريط الأزرق بالضربات" },
        { "SPECIAL READY!  Press {0} / {1} for a POWER PUNCH that hits every enemy around you",
          "الضربة الخاصة جاهزة!  اضغط {0} / {1} لضربة تصيب كل الأعداء حولك" },
        { "NO MEDKITS", "لا توجد حقيبة إسعاف" },
        { "HEALTH IS FULL", "الصحة ممتلئة" },
        { "NO POWER-UP", "لا توجد طاقة" },
        { "POWER UP!", "طاقة!" },
        { "MEDKIT  +1   (1 / D-pad left)", "حقيبة إسعاف  +1   (1 / D-pad left)" },
        { "MEDKIT BAG FULL ({0}/{0}) - it will wait here", "الحقيبة ممتلئة ({0}/{0}) - ستبقى هنا" },
        { "You already carry a power-up - use it first ({0})", "معك طاقة بالفعل - استخدمها أولا - {0}" },
        { "POWER-UP  +1   (2 / D-pad right)", "طاقة  +1   (2 / D-pad right)" },
        { "You already hold a pipe", "معك ماسورة بالفعل" },
        { "PIPE!  Longer reach and harder hits for {0} hits", "ماسورة!  مدى أطول وضربات أقوى لعدد {0} ضربات" },
        { "The pipe broke!", "انكسرت الماسورة!" },

        // checkpoints
        { "Press {0} / {1} to PLACE A CHECKPOINT", "اضغط {0} / {1} لوضع نقطة حفظ" },
        { "CHECKPOINT PLACED", "تم وضع نقطة الحفظ" },
        { "BACK AT THE CHECKPOINT", "رجعت إلى نقطة الحفظ" },
        { "CONTINUE", "متابعة" },
        { "Place checkpoint", "وضع نقطة حفظ" },
        { "Checkpoints", "نقاط الحفظ" },
        { "Walk up to a blue lantern post and press Place checkpoint. If you are knocked out, CONTINUE starts you there.",
          "اقترب من عمود الفانوس الأزرق واضغط وضع نقطة حفظ. إذا سقطت، زر متابعة يعيدك إليها." },

        // chapter 0: training
        { "A BOXER FROM THE OLD NEIGHBOURHOOD", "ملاكم من الحي القديم" },
        { "CHAPTER 1  -  THE MARKET", "الفصل الأول  -  السوق" },
        { "CHAPTER 0  -  TRAINING", "الفصل صفر  -  التدريب" },
        { "TRAINING COMPLETE", "انتهى التدريب" },
        { "COACH SALIM", "المدرب سالم" },
        { "GOOD!", "ممتاز!" },
        { "Hold Run on the way!", "اضغط الجري وأنت في الطريق!" },
        { "Graduate", "المتخرج" },
        { "Finish Coach Salim's training.", "أنه تدريب المدرب سالم." },
        { "Karim! You came. Good.\nNo one fights in my market before training with me.", "كريم! جئت. جيد.\nلا أحد يقاتل في سوقي قبل أن يتدرب معي." },
        { "First, your feet. Walk to the glowing circle.", "أولا قدماك. امش إلى الدائرة المضيئة." },
        { "Move: {0} or left stick", "تحرك: {0} أو الذراع الأيسر" },
        { "Now hold Run and sprint to the next circle.", "الآن اضغط الجري واركض إلى الدائرة التالية." },
        { "Hold {0} and reach the circle", "اضغط {0} واصل إلى الدائرة" },
        { "The bag. Short, fast punches.\nPress Punch again and again.", "الكيس. لكمات قصيرة وسريعة.\nاضغط اللكمة مرة بعد مرة." },
        { "Punch the bag  {0}/{1}  ({2})", "الكم الكيس  {0}/{1}  -  {2}" },
        { "Faster! Three quick presses make a chain:\njab, cross, uppercut.", "أسرع! ثلاث ضغطات سريعة تصنع سلسلة:\nلكمة، ثم لكمة، ثم لكمة صاعدة." },
        { "Finish a 3-punch chain  {0}/{1}", "أكمل سلسلة من 3 لكمات  {0}/{1}" },
        { "Heavy punch. Slower, but it hurts.", "اللكمة القوية. أبطأ، لكنها تؤلم." },
        { "Heavy punches on the bag  {0}/{1}  ({2})", "لكمات قوية على الكيس  {0}/{1}  -  {2}" },
        { "Lazy? The Combo button throws a whole string for you.", "كسلان؟ زر السلسلة يرمي الضربات كلها عنك." },
        { "Use Combo on the bag  {0}/{1}  ({2})", "استخدم السلسلة على الكيس  {0}/{1}  -  {2}" },
        { "The market is full of junk in the way.\nJump over the bench.", "السوق مليء بالأغراض في الطريق.\nاقفز فوق المقعد." },
        { "Jump: {0}", "اقفز: {0}" },
        { "Too low to jump? Get down and go under the bar.", "منخفض جدا للقفز؟ انحن وامر تحت العارضة." },
        { "Hold Crouch: {0}", "اضغط الانحناء: {0}" },
        { "In the market you will see lantern posts like this one.\nLight one, and if you fall, you start again there.", "في السوق سترى أعمدة فوانيس مثل هذا.\nأشعل واحدا، وإذا سقطت تبدأ من عنده." },
        { "Place a checkpoint: {0}", "ضع نقطة حفظ: {0}" },
        { "Into the ring. My boy will throw punches.\nHold Block and take them on your gloves.", "إلى الحلبة. فتاي سيرمي لكمات.\nاضغط الصد وتلقها على قفازيك." },
        { "Block punches  {0}/{1}  ({2})", "صد اللكمات  {0}/{1}  -  {2}" },
        { "Better: tap Block just before his punch lands.\nThat is a parry. He will be stunned.", "الأفضل: اضغط الصد قبل وصول لكمته مباشرة.\nهذا صد مثالي، وسيترنح." },
        { "Parry a punch  {0}/{1}", "صد مثالي  {0}/{1}" },
        { "Do not stand there. Dodge to slip away.", "لا تقف مكانك. راوغ لتفلت." },
        { "Dodge  {0}/{1}  ({2})", "راوغ  {0}/{1}  -  {2}" },
        { "Your blue bar fills when you hit and get hit.\nIt is full now. Let it all out!", "شريطك الأزرق يمتلئ حين تضرب وتضرب.\nإنه ممتلئ الآن. أطلق كل شيء!" },
        { "Use Special: {0}", "الضربة الخاصة: {0}" },
        { "You are hurt. Never fight hurt.\nCrates in the market drop medkits. Use one now.", "أنت مصاب. لا تقاتل وأنت مصاب.\nصناديق السوق فيها حقائب إسعاف. استخدم واحدة." },
        { "Use a medkit: {0}", "استخدم حقيبة إسعاف: {0}" },
        { "Last test. Two of them at once.\nShow me everything I taught you.", "الاختبار الأخير. اثنان معا.\nأرني كل ما علمتك." },
        { "Win the sparring  {0}/{1}", "اربح النزال  {0}/{1}" },
        { "Good. You are ready, Karim.\nGo to the market. They are waiting for you.", "جيد. أنت جاهز يا كريم.\nاذهب إلى السوق. إنهم ينتظرونك." },

        // chapters 2 and 3
        { "CHAPTER 2  -  THE WORKSHOP", "الفصل الثاني  -  الورشة" },
        { "CHAPTER 3  -  THE STATION", "الفصل الثالث  -  المحطة" },
        { "SCRAP YARD", "ساحة الخردة" },
        { "GARAGE HALL", "صالة الورشة" },
        { "PARTS WAREHOUSE", "مخزن قطع الغيار" },
        { "DIRGHAM'S SCRAPYARD", "خردة ضرغام" },
        { "ENTRANCE HALL", "صالة المدخل" },
        { "PLATFORM ONE", "الرصيف الأول" },
        { "CONCOURSE", "الصالة الرئيسية" },
        { "THE DEPOT", "ساحة القطارات" },
        { "DIRGHAM  -  WORKSHOP BOSS", "ضرغام  -  زعيم الورشة" },
        { "NADER  -  GANG LEADER", "نادر  -  زعيم العصابة" },
        { "DIRGHAM IS ENRAGED!", "ضرغام غاضب!" },
        { "NADER IS ENRAGED!", "نادر غاضب!" },
        { "WORKSHOP CLEARED", "تم تحرير الورشة" },
        { "STATION CLEARED", "تم تحرير المحطة" },

        { "Grease Monkey", "سيد الورشة" },
        { "Defeat Dirgham in his workshop.", "اهزم ضرغام في ورشته." },
        { "Last Stop", "المحطة الأخيرة" },
        { "Defeat Nader at the station.", "اهزم نادر في المحطة." },

        { "SPACE / Cross to skip", "SPACE / Cross للتخطي" },

        // hazards
        { "Watch out!  Hold CROUCH to duck under the swinging load", "انتبه!  اضغط الانحناء لتمر تحت الحمل المتأرجح" },
        { "Rolling barrels!  JUMP over them", "براميل تتدحرج!  اقفز فوقها" },
        { "A cart!  Slip past behind it", "عربية!  عدّي من وراها" },
        { "A swinging bag!  Wait for it, then run past", "شوال بيتمرجح!  استنى وبعدين اجري" },
        { "Last test. Three of them at once, and watch the ceiling.\nShow me everything I taught you.", "آخر اختبار. تلاتة مرة واحدة، وخلي بالك من فوق.\nوريني كل اللي علمتهولك." },
        { "Plug in a controller for player 2", "وصّل دراع للاعب التاني" },
        { "Player 2 is down!  Stand next to him and hold INTERACT", "اللاعب التاني وقع!  اقف جنبه واضغط INTERACT مطوّل" },
        { "Player 1 is down!  Stand next to him and hold INTERACT", "اللاعب الأول وقع!  اقف جنبه واضغط INTERACT مطوّل" },
        { "REVIVING", "بيقوم" },
        { "BACK", "رجوع" },
        { "NEXT", "التالي" },
        { "SKIP", "تخطي" },
        { "Enter / Right: next      Backspace / Left: back      Esc / Options: skip", "Enter / يمين: التالي      Backspace / شمال: رجوع      Esc / Options: تخطي" },
        { "PLAYER 2 JOINED!", "اللاعب التاني دخل!" },
        { "PLAYER 2:  PRESS START TO JOIN", "اللاعب 2:  دوس START عشان تدخل" },
        { "Enter / Cross: next      Esc / Options: skip", "Enter / إكس: التالي      Esc / Options: تخطي" },
        { "DOWN", "واقع" },
        { "CO-OP", "لعب جماعي" },
        { "BACK ON HIS FEET!", "رجع وقف على رجليه!" },
        { "PLAYERS: 1", "اللاعبين: 1" },
        { "PLAYERS: 2", "اللاعبين: 2" },
        { "PLAYER 2", "اللاعب 2" },
        { "Look out above!  Get out of the red circle", "خلي بالك من فوق!  اطلع برا الدايرة الحمرا" },
        { "A swinging pole!  JUMP over it", "عمود بيلف!  اقفز فوقه" },
        { "Hot oil!  Wait for the splash to stop, then run past", "زيت سخن!  استنى لما يهدى وبعدين اجري" },
        { "Rolling tyres!  JUMP over them", "كاوتشات بتتدحرج!  اقفز فوقها" },
        { "Runaway luggage!  JUMP over it", "شنط سايبة!  اقفز فوقها" },
        { "A service cart!  Slip past behind it", "عربية خدمة!  عدّي من وراها" },
        { "SHAHEEN CALLS HIS MEN!", "شاهين بينادي رجالته!" },
        { "DIRGHAM CALLS HIS MEN!", "ضرغام بينادي رجالته!" },
        { "NADER CALLS HIS MEN!", "نادر بينادي رجالته!" },
        { "SHAHEEN IS BACK!", "شاهين رجع!" },
        { "DIRGHAM IS BACK!", "ضرغام رجع!" },
        { "NADER IS BACK!", "نادر رجع!" },
        { "Steam!  Wait for the burst to stop, then run past", "بخار!  انتظر حتى يتوقف ثم اجر" },
        { "A swinging bar!  JUMP over it", "عارضة تتأرجح!  اقفز فوقها" },

        { "FIRST PERSON VIEW", "منظور الشخص الأول" },
        { "THIRD PERSON VIEW", "منظور الشخص الثالث" },
        { "Camera view", "زاوية الكاميرا" },
        { "Camera", "الكاميرا" },
        { "Third person", "شخص ثالث" },
        { "First person", "شخص أول" },
        { "Look sensitivity", "حساسية النظر" },
        { "First person: the mouse or right stick looks around, movement keys strafe. Switch any time with Camera view.",
          "الشخص الأول: الفأرة أو الذراع الأيمن للنظر، وأزرار الحركة للتحرك. بدل في أي وقت بزر الكاميرا." },

        // boss introductions
        { "SHAHEEN", "شاهين" }, { "DIRGHAM", "ضرغام" }, { "NADER", "نادر" },
        { "THE MARKET BOSS", "زعيم السوق" }, { "THE WORKSHOP BOSS", "زعيم الورشة" }, { "THE GANG LEADER", "زعيم العصابة" },
        { "CRIMES:  {0}", "جرائمه:  {0}" }, { "TERRITORY:  {0}", "منطقته:  {0}" },
        { "Takes protection money from every stall keeper", "يأخذ الإتاوة من كل بائع في السوق" },
        { "The old market", "السوق القديم" },
        { "Stolen cars, a chop shop, beatings for hire", "سيارات مسروقة، تفكيك قطع، ضرب بالأجرة" },
        { "The industrial workshops", "منطقة الورش" },
        { "Runs the whole gang: protection money, threats, smuggling", "يدير العصابة كلها: إتاوات، تهديد، تهريب" },
        { "The central station and the whole city", "المحطة الرئيسية والمدينة كلها" },

        // settings
        { "GENERAL", "عام" },
        { "KEYBOARD", "لوحة المفاتيح" },
        { "CONTROLLER", "اليد" },
        { "ACHIEVEMENTS", "الإنجازات" },
        { "RESET ALL", "إعادة الكل" },
        { "Esc to cancel", "Esc للإلغاء" },
        { "LANGUAGE", "اللغة" },
        { "Language", "اللغة" },
        { "The game restarts at the main menu in the new language.", "تعود اللعبة إلى القائمة الرئيسية باللغة الجديدة." },
        { "AUDIO", "الصوت" },
        { "Music volume", "صوت الموسيقى" },
        { "Effects volume", "صوت المؤثرات" },
        { "GAMEPLAY", "اللعب" },
        { "Difficulty", "الصعوبة" },
        { "Easy: enemies hit softer and have less health. Hard: the opposite, and a better rank.",
          "سهل: الأعداء أضعف وصحتهم أقل. صعب: العكس، مع تقييم أفضل." },
        { "Hit freeze", "توقف الضربة" },
        { "A tiny pause when a punch lands, so hits feel heavy. Turn off if it feels like lag.",
          "توقف قصير جدا عند الضربة لتشعر بقوتها. أطفئه إذا شعرت ببطء." },
        { "DISPLAY", "الشاشة" },
        { "Fullscreen", "ملء الشاشة" },
        { "HOW TO PLAY", "طريقة اللعب" },
        { "Special (blue bar)", "الضربة الخاصة (الشريط الأزرق)" },
        { "Fill the bar by landing hits, taking hits and parrying. Then press Special for a punch that hits everyone around you.",
          "املأ الشريط بالضرب وتلقي الضربات والصد. ثم اضغط الخاصة لضربة تصيب كل من حولك." },
        { "Medkit and power-up", "حقيبة الإسعاف والطاقة" },
        { "Collect them from crates and secret areas. Use them any time with their buttons.",
          "اجمعها من الصناديق والأماكن السرية. استخدمها في أي وقت بأزرارها." },
        { "Parry", "الصد المثالي" },
        { "Press Block just before an enemy's punch lands to stun them and gain energy.",
          "اضغط الصد قبل وصول ضربة العدو مباشرة لتشله وتكسب طاقة." },
        { "MOVEMENT", "الحركة" },
        { "COMBAT", "القتال" },
        { "ITEMS AND MENU", "الأدوات والقائمة" },
        { "Button layout", "ترتيب الأزرار" },
        { "Stick left / right axis", "محور الذراع يمين / يسار" },
        { "Stick up / down axis", "محور الذراع أعلى / أسفل" },
        { "If up/down does not move the boxer, push the stick up and pick the axis that moves below.",
          "إذا لم يتحرك الملاكم لأعلى وأسفل، ادفع الذراع لأعلى واختر المحور الذي يتغير بالأسفل." },
        { "Invert up / down", "عكس أعلى / أسفل" },
        { "Live stick test", "اختبار الذراع" },
        { "MOVEMENT BUTTONS", "أزرار الحركة" },
        { "COMBAT BUTTONS", "أزرار القتال" },
        { "Unlocked", "المفتوحة" },
        { "UNLOCKED", "مفتوح" },
        { "locked", "مغلق" },
        { "On", "تشغيل" },
        { "Off", "إيقاف" },
        { "Default", "افتراضي" },
        { "Axis {0}", "محور {0}" },
        { "Easy", "سهل" },
        { "Normal", "عادي" },
        { "Hard", "صعب" },
        { "Generic PS-style", "يد بلايستيشن عامة" },
        { "Controller connected:  {0}", "اليد متصلة:  {0}" },
        { "No controller connected", "لا توجد يد متصلة" },
        { "Press a controller button for\n{0}", "اضغط زرا في اليد من أجل\n{0}" },
        { "Press a key or mouse button for\n{0}", "اضغط مفتاحا أو زر الفأرة من أجل\n{0}" },

        // action names
        { "Punch", "لكمة" },
        { "Heavy punch", "لكمة قوية" },
        { "Combo", "سلسلة ضربات" },
        { "Dodge", "مراوغة" },
        { "Block / parry", "صد" },
        { "Jump", "قفز" },
        { "Crouch", "انحناء" },
        { "Run (hold)", "جري (مع الضغط)" },
        { "Use medkit", "استخدام حقيبة الإسعاف" },
        { "Use power-up", "استخدام الطاقة" },
        { "Special", "الضربة الخاصة" },
        { "Pause", "إيقاف مؤقت" },
        { "Move up", "تحرك لأعلى" },
        { "Move down", "تحرك لأسفل" },
        { "Move left", "تحرك يسارا" },
        { "Move right", "تحرك يمينا" },

        // achievements
        { "First Round", "الجولة الأولى" },
        { "Knock out your first gang member.", "أسقط أول فرد من العصابة." },
        { "Combo Artist", "فنان السلاسل" },
        { "Land a 15-hit combo.", "نفذ سلسلة من 15 ضربة." },
        { "Iron Guard", "الحارس الحديدي" },
        { "Parry 5 attacks in one run.", "صد 5 هجمات صدا مثاليا في جولة واحدة." },
        { "Untouchable", "لا يمس" },
        { "Clear a fight without taking damage.", "أنه قتالا دون أن تصاب." },
        { "Power Punch", "ضربة القوة" },
        { "Hit 3 enemies with one Special.", "أصب 3 أعداء بضربة خاصة واحدة." },
        { "Street Tools", "أدوات الشارع" },
        { "Knock out an enemy with a pipe.", "أسقط عدوا بالماسورة." },
        { "Crate Smasher", "محطم الصناديق" },
        { "Break every crate in the market.", "اكسر كل صناديق السوق." },
        { "Explorer", "المستكشف" },
        { "Find both secret yards in the market.", "اعثر على المكانين السريين في السوق." },
        { "Market Champion", "بطل السوق" },
        { "Defeat Shaheen, the market boss.", "اهزم شاهين زعيم السوق." },
        { "Legend of the Market", "أسطورة السوق" },
        { "Finish the market with an S rank.", "أنه السوق بتقييم S." },
    });
}
