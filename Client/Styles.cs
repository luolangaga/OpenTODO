namespace OpenTodo;

public sealed partial class MainPage
{
    protected override string GlobalStyleSheet => """
    .mailBlue {background:#106ebe;}
    .mailBlue .wordmark {color:white;font-size:18px;}
    .mailBlue .caption:hover,.mailBlue .tool:hover {background:#095699;}
    .mailCanvas {background:#f4f5f7;}
    .mailContent {padding:4px 10px 10px 0;}
    .mailRail {width:52px;align-items:center;padding:10px 0;background:#edf0f4;margin-right:8px;}
    .mailRail .tool {width:40px;height:40px;}
    .ribbon {padding:6px 10px;background:#fff;border:1px solid #e0e4e9;border-radius:8px;box-shadow:0 2px 4px rgba(20,33,59,0.10);flex-shrink:0;}
    .folders {width:210px;flex-shrink:0;padding:16px 10px 0 0;}
    .folders .cap {padding-left:9px;}
    .accountRow {padding:0 6px;height:38px;}
    .folder {height:37px;flex-shrink:0;padding:0 14px;border-radius:5px;}
    .folder:hover,.accountRow:hover {background:#e3e8ef;}
    .folder.current {background:#dce6f1;}
    .filters {height:46px;padding:0 10px;border-bottom:1px solid #e7e9ed;flex-shrink:0;}
    .tabOn {border-bottom:3px solid #116ebd;}
    .mailItem {height:84px;flex-shrink:0;padding:0 13px;border-bottom:1px solid #e9edf1;border-left:3px solid transparent;}
    .mailItem:hover {background:#eff6fc;}
    .mailItem.unread {border-left:3px solid #1573bc;}
    .mailItem.selectedMail {background:#d7ebfe;border-left:3px solid #005a9e;}
    .avatar.hue0 {background:#f4dfba;} .avatar.hue1 {background:#d2eddb;} .avatar.hue2 {background:#ecdaf5;} .avatar.hue3 {background:#d3e7ff;}
    .dayRow {padding:0 16px;height:30px;background:#f3f5f7;flex-shrink:0;}
    .snippet {color:#647485;white-space:nowrap;text-overflow:ellipsis;overflow:hidden;font-size:13px;}
    .reader {background:#fafbfd;padding:18px;border:1px solid #dadee5;border-radius:0 8px 8px 0;}
    .subject {font-size:19px;font-weight:600;color:#182e47;white-space:pre-wrap;line-height:26px;}
    .setup {align-items:center;padding:24px;}
    .connect {width:560px;padding:26px;}
    .app { width:100%; height:100%; display:flex; position:relative; background:#f3f5f9; color:#24354b; font-size:14px; }
    .row,.nav,.profile,.notice,.caption,.cell,.logo,.avatar,.emptyIcon,.tool { display:flex; flex-direction:row; align-items:center; }
    .col { display:flex; flex-direction:column; min-width:0; min-height:0; }
    .grow { flex:1; min-width:0; min-height:0; }
    .scroll { overflow-y:auto; }
    .g4 {gap:4px;} .g6 {gap:6px;} .g8 {gap:8px;} .g10 {gap:10px;} .g12 {gap:12px;} .g16 {gap:16px;} .g24 {gap:24px;}
    .hit { cursor:pointer; transition:background-color 150ms cubic-bezier(0.2,0.7,0.2,1); }
    .body,.navtext,.bold,.finished { font-size:14px; color:#26354a; white-space:nowrap; overflow:hidden; text-overflow:ellipsis; }
    .navtext {font-weight:400;color:#273448;} .bold {font-weight:650;}
    .small,.tiny,.cap {font-size:13px;color:#61718a;} .tiny {font-size:12px;} .cap {font-size:11px;font-weight:650;letter-spacing:1px;}
    .finished {color:#8392a7;text-decoration:line-through;}
    .link {font-weight:600; color:#2a61b5;font-size:13px;}
    .ink {color:#40556e;} .muted {color:#7586a0;} .faint{color:#b6c3d4;}
    .blue {color:#155fc4;} .green{color:#24877a;} .orange{color:#dd8a25;} .red{color:#c24a52;} .purple{color:#8465cc;} .white {color:#fff;}
    .workspace,.mailBody {align-items:stretch;}
    .titlebar {height:52px;flex-shrink:0;}
    .appName {padding-left:14px;width:222px;}
    .wordmark {font-size:15px;font-weight:650;color:#243147;}
    .logo,.avatar,.emptyIcon,.tool,.caption,.cell {justify-content:center;flex-shrink:0;}
    .logo {width:25px;height:25px;border-radius:7px;background:#1465cc;}
    .finder {width:355px;height:34px;padding:0 10px;background:white;border-radius:6px;border:1px solid #d9dee6;}
    .finder:focus-within {border-color:#fff;box-shadow:0 0 0 2px rgba(255,255,255,0.36);}
    .plain,.plain:focus,.plain:focus-visible {outline:none;outline-width:0;border:0;box-shadow:none;}
    .side > * {flex-shrink:0;}
    .schedule {border-radius:7px;background:#fff;border:1px solid #e2e7ee;flex-shrink:0;overflow:hidden;}
    .scheduleRow {padding:0 10px;height:43px;min-height:43px;flex-shrink:0;border-bottom:1px solid #eef1f6;}
    .scheduleRow:hover {background:#edf5fc;}
    .fieldGroup {min-height:56px;flex-shrink:0;}
    .plain {background:transparent;border:0;height:32px;font-size:14px;color:#192d44;}
    .traffic {width:78px;} .space {width:12px;}
    .caption {width:46px;height:50px;}
    .caption:hover {background:#e3e7ed;} .close:hover {background:#ffbdbe;}
    .railSelected {background:#fff;border-left:3px solid #116ebd;}
    .mailBlue .logo {background:transparent;}
    .taskCanvas {background:#fff;border:1px solid #dadee5;border-radius:8px;overflow:hidden;}
    .taskCanvas .composer,.taskCanvas .sheet {border:0;border-radius:0;box-shadow:none;}
    .taskCanvas .composer {border-bottom:1px solid #e3e7ee;}
    .taskCanvas .composer:focus-within {border-bottom:2px solid #1269bc;}
    .taskCanvas .cards {padding:0 10px 10px;background:#f6f8fb;}
    .taskCanvas .columns {min-height:32px;background:#f5f7fa;}
    .taskCanvas .filters {background:white;}
    .taskCanvas .chosen {background:#d7ebfe;border-left:3px solid #005a9e;padding-left:11px;}
    .stripe {width:3px;height:19px;border-radius:2px;background:#1665cc;}
    .blank {background:transparent;}
    .total {min-width:23px;height:21px;padding:0 5px;justify-content:center;border-radius:10px;background:#e8edf5;}
    .active .total {background:#e4effe;}
    .listHeading {height:38px;padding:0 6px 0 14px;}
    .flight {position:absolute;top:0;left:0;z-index:5;width:18px;height:18px;pointer-events:none;}
    .arriving {position:relative;border-color:transparent;box-shadow:none;}
    .edge {position:absolute;left:0;right:0;bottom:0;height:1px;background:#aacdf4;pointer-events:none;}
    .boxEdge {top:0;height:auto;background:transparent;border:1px solid #aacdf4;border-radius:8px;}
    .result {width:370px;align-items:center;padding:14px 26px 30px;background:#fff;border:1px solid #d8e4ef;border-radius:15px;box-shadow:0 18px 54px rgba(18,49,88,0.21);}
    .celebration,.successDisc,.check {display:flex;align-items:center;justify-content:center;}
    .celebration {width:200px;height:162px;position:relative;}
    .successDisc {width:76px;height:76px;background:#1465cf;border-radius:38px;box-shadow:0 7px 16px rgba(20,101,207,0.25);}
    .halo {position:absolute;left:54px;top:35px;width:92px;height:92px;border-radius:46px;border:2px solid #8dc4ff;opacity:0;}
    .spark {position:absolute;left:97px;top:78px;width:6px;height:6px;border-radius:3px;opacity:0;background:#2572e6;}
    .spark1 {height:10px;border-radius:2px;background:#03ab91;}
    .live {opacity:1;} .spark2 {background:#e5a026;}
    .avatar {width:36px;height:36px;border-radius:18px;background:#dfeafa;}
    .nav {height:37px;flex-shrink:0;gap:10px;padding:0 10px 0 2px;border-radius:5px;}
    .nav:active {background:#dae5f6;}
    .nav:hover,.tool:hover,.cmd:hover,.profile:hover,.option:hover,.cell:hover,.due:hover {background:#e7edf5;}
    .active,.active:hover {background:#e7f0fc;}
    .nav.active {background:#dce6f1;}
    .active .navtext {color:#174d96;font-weight:650;}
    .section {padding:6px 14px;min-height:41px;background:#f7f8fa;flex-shrink:0;} .group {padding:8px 10px;}
    .divider {height:1px;background:#dfe4eb;margin:6px;flex-shrink:0;}
    .profile {padding:10px;gap:10px;border-radius:9px;background:#fafbfd;border:1px solid #e5eaf1;}
    .canvas {padding:22px 26px;background:#f9fafb;border:1px solid #e2e5ea;border-radius:10px 0 0 0;}
    .notice {background:#fff1d9;padding:10px 14px;margin-bottom:12px;border-radius:7px;gap:10px;}
    .headline {font-size:24px;line-height:34px;font-weight:700;color:#185abd;white-space:nowrap;text-overflow:ellipsis;overflow:hidden;}
    .counter {font-size:14px;font-weight:600;color:#647890;}
    .tool {width:32px;height:32px;border-radius:5px;}
    .cmd {height:34px;padding:0 10px;border-radius:5px;}
    .current {background:#e7f0fc;}
    .composer,.sheet,.card,.cardRow {background:#fff;border:1px solid #e2e5e9;border-radius:8px;box-shadow:0 2px 5px rgba(22,44,75,0.06);}
    .composer {flex-shrink:0;overflow:hidden;}
    .entry {height:53px;padding:0 13px 0 20px;}
    .footer {border-top:1px solid #edf0f4;padding:6px 13px;background:#fafbfd;min-height:46px;}
    .empty {padding-top:76px;align-items:center;justify-content:center;}
    .emptyIcon {height:66px;width:66px;border-radius:33px;background:#edf4fe;margin-bottom:4px;}
    .emptyTitle {font-size:18px;font-weight:600;color:#284266;}
    .columns,.task {padding:0 14px;min-height:56px;flex-shrink:0;border-bottom:1px solid #eef0f4;}
    .columns {min-height:40px;} .due {width:126px;height:34px;border-radius:5px;padding-left:7px;}
    .task:hover {background:#f4f7fb;} .chosen,.chosen:hover {background:#e7f0fc;} .rowInfo{padding:9px 0;}
    .leaving,.leaving:hover {background:#ebf8f4;}
    .cards {gap:7px;}
    .side {width:32%;min-width:310px;max-width:425px;flex-shrink:0;background:#fafbfd;padding:18px;border:1px solid #dadee5;border-radius:8px;margin-left:6px;}
    .card {padding:18px 20px;flex-shrink:0;}
    .wrap {flex-wrap:wrap;}
    .overlay,.shade {position:absolute;left:0;top:0;right:0;bottom:0;}
    .overlay {display:flex;align-items:center;justify-content:center;z-index:99;}
    .shade {background:rgba(14,30,54,0.13);}
    .fly {position:relative;width:314px;padding:16px;border:1px solid #dce2ea;background:white;border-radius:10px;box-shadow:0 10px 36px rgba(23,42,73,0.19);}
    .cell {width:40px;height:31px;border-radius:6px;}
    .now {background:#eaf3ff;} .picked,.picked:hover {background:#1465cc;}
    .option {height:35px;padding:0 9px;border-radius:5px;}
    .note {min-height:104px;} .letter {min-height:235px;}
    .prose {white-space:pre-wrap;line-height:23px;font-size:14px;color:#334358;}
    .wrap {flex-wrap:wrap;} .mailList {width:29%;min-width:265px;max-width:380px;flex-shrink:0;background:white;border-radius:8px 0 0 8px;border:1px solid #dadee5;overflow:hidden;} .mailBody {align-items:stretch;}
    .sectionTitle {font-size:18px;font-weight:650;color:#203a5a;}
    .danger {color:#bd3844;font-size:14px;} .pageTitle{font-size:26px;font-weight:700;color:#1e3756;}
    """;
}







