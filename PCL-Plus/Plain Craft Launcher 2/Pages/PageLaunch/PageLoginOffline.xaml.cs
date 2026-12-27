using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PCL.Core.App;
using PCL.Core.App.Localization;
using PCL.Core.Minecraft.Profile;
using PCL.Core.Minecraft.Profile.Models;
using PCL.Core.Utils.Validate;

namespace PCL;

public partial class PageLoginOffline
{
    public PageLoginOffline()
    {
        // Handles
        InitializeComponent();
        BtnBack.Click += BtnBack_Click;
        BtnAuth.Click += BtnAuth_Click;
        RadioUuidCustom.Check += RadioUuid_Checked;
        RadioUuidStandard.Check += RadioUuid_Checked;
        RadioUuidLegacy.Check += RadioUuid_Checked;
        BtnLogin.Click += BtnLogin_Click;
        TextName.TextChanged += TextName_TextChanged;
        TextName.KeyDown += TextName_KeyDown;
        Loaded += (_, _) => Reload();
    }

    /// <summary>
    ///     进入离线登录页时的状态初始化。
    /// </summary>
    public void Reload()
    {
        ProfileService.IsCreatingProfile = true;
        States.Game.LoginMethod = "Offline";
        if (string.IsNullOrWhiteSpace(TextName.Text))
        {
            var lastOffline = ProfileService.Profiles.LastOrDefault(p => p.ProfileType == ProfileType.Offline);
            if (lastOffline is not null)
                TextName.Text = lastOffline.UserName;
            else
                ModBase.RunInUi(() => TextName.Focus());
        }
    }

    private void BtnBack_Click(object sender, EventArgs e)
    {
        ProfileService.IsCreatingProfile = false;
        ModBase.RunInUi(() => ModMain.frmLaunchLeft.RefreshPage(true));
    }

    /// <summary>
    ///     直接前往第三方登录，无需进入实例设置。
    /// </summary>
    private void BtnAuth_Click(object sender, EventArgs e)
    {
        ModMain.frmLaunchLeft.SwitchLoginType(PageLaunchLeft.PageType.Auth);
    }

    private void RadioUuid_Checked(object sender, ModBase.RouteEventArgs e)
    {
        if (RadioUuidCustom.Checked)
        {
            TextUuidTitle.Visibility = Visibility.Visible;
            TextUuid.Visibility = Visibility.Visible;
        }
        else
        {
            TextUuidTitle.Visibility = Visibility.Collapsed;
            TextUuid.Visibility = Visibility.Collapsed;
        }
    }

    private void TextName_TextChanged(object sender, TextChangedEventArgs e)
    {
        // 输入变化时实时刷新自定义 UUID 的可用状态，保持界面反馈一致
        if (RadioUuidCustom.Checked && string.IsNullOrWhiteSpace(TextUuid.Text) &&
            !string.IsNullOrWhiteSpace(TextName.Text))
            TextUuid.Text = ProfileUi.GetOfflineUuid(TextName.Text);
    }

    private void TextName_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        BtnLogin_Click(BtnLogin, new EventArgs());
    }

    private void BtnLogin_Click(object sender, EventArgs e)
    {
        // 玩家 ID 输入检查
        var username = (TextName.Text ?? "").Trim();
        if (string.IsNullOrWhiteSpace(username))
        {
            HintService.Hint(Lang.Text("Launch.Account.Offline.EmptyPlayerId"), HintType.Error);
            TextName.Focus();
            return;
        }

        var usernameValidateResult = new RegexValidator("^[A-z0-9_]{3,16}$").Validate(username);
        if (!usernameValidateResult.IsValid)
        {
            if (ModMain.MyMsgBox(
                    Lang.Text("Launch.Account.Offline.InvalidPlayerId.Message"),
                    Lang.Text("Launch.Account.Offline.InvalidPlayerId.Title"), Lang.Text("Common.Action.Continue"),
                    Lang.Text("Common.Action.Cancel"), isWarn: true, forceWait: true) == 2)
                return;
        }

        // UUID
        string userUuid;
        if (RadioUuidCustom.Checked)
        {
            // 自定义输入检查
            var uuidInput = (TextUuid.Text ?? "").Replace("-", "").Trim();
            var uuidValidateResult = new RegexValidator("^[a-fA-F0-9]{32}$").Validate(uuidInput);
            if (!uuidValidateResult.IsValid)
            {
                HintService.Hint(Lang.Text("Launch.Account.Offline.InvalidUuid", uuidValidateResult), HintType.Error);
                TextUuid.Focus();
                return;
            }

            userUuid = uuidInput.ToLowerInvariant();
        }
        else if (RadioUuidLegacy.Checked)
        {
            userUuid = ProfileUi.GetOfflineUuid(username, isLegacy: true);
        }
        else
        {
            userUuid = ProfileUi.GetOfflineUuid(username);
        }

        // 重复档案检查，避免在切换登录方式后产生同名冗余档案
        var duplicated = ProfileService.Profiles.FirstOrDefault(p =>
            p.ProfileType == ProfileType.Offline &&
            string.Equals(p.UserName, username, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(p.Uuid, userUuid, StringComparison.OrdinalIgnoreCase));
        if (duplicated is not null)
        {
            ProfileService.IsCreatingProfile = false;
            ProfileService.Select(duplicated);
            HintService.Hint(Lang.Text("Launch.Account.Offline.Existing", username), HintType.Info);
            ModBase.RunInUi(() => ModMain.frmLaunchLeft.RefreshPage(true));
            return;
        }

        // 创建档案
        var newProfile = new McProfile
        {
            ProfileType = ProfileType.Offline,
            Uuid = userUuid,
            UserName = username,
            Description = "",
            AccessToken = userUuid,
            ClientToken = userUuid,
            ProfileId = Guid.NewGuid().ToString("N")
        };
        ProfileService.Add(newProfile);
        ProfileService.IsCreatingProfile = false;
        States.Game.LoginMethod = "Offline";
        HintService.Hint(Lang.Text("Launch.Account.Profile.Created"), HintType.Success);
        ModBase.RunInUi(() => ModMain.frmLaunchLeft.RefreshPage(true));
    }
}
