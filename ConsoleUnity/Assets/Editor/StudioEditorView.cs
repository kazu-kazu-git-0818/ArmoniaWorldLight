using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class StudioEditorView
{
    const string Rehearsal="Armonia.Focus.StudioEditorPreview";

    const string ShowShelf="Armonia.Palette.StudioEditorShelf";

    [MenuItem("Armonia/配色ライブラリを開く")]
    public static void OpenPalettes()
    {
        if(EditorApplication.isPlaying) {RevealShelf();ShowGame();return;}
        SessionState.SetBool(ShowShelf,true);
        Open();
    }

    static void RevealShelf()
    {
        foreach(var button in Object.FindObjectsOfType<Button>())
            if(button.name=="Choose palette" && button.isActiveAndEnabled) {button.onClick.Invoke();return;}
    }

    [MenuItem("Armonia/照明卓を開く")]
    public static void Open()
    {
        if(!EditorApplication.isPlaying)
        {
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            EditorSceneManager.OpenScene("Assets/Prism Studio.unity");
            SessionState.SetBool(Rehearsal,true);
            EditorApplication.isPlaying=true;
        }
        else ShowGame();
    }

    [InitializeOnLoadMethod]
    static void WatchPlayMode()
    {
        EditorApplication.update-=Prepare;
        EditorApplication.update+=Prepare;
    }

    static void Prepare()
    {
        if(!EditorApplication.isPlaying || !SessionState.GetBool(Rehearsal,false))return;
        foreach(var button in Object.FindObjectsOfType<Button>())
        {
            if(button.name!="Quick cool" || !button.isActiveAndEnabled)continue;
            SessionState.SetBool(Rehearsal,false);
            button.onClick.Invoke();
            foreach(var view in Object.FindObjectsOfType<Button>())
                if(view.name=="Front stage view"){view.onClick.Invoke();break;}
            if(SessionState.GetBool(ShowShelf,false)) {
                SessionState.SetBool(ShowShelf,false);
                RevealShelf();
                Debug.Log("ArmoniaWorldLight / Palette shelf ready");
            }
            ShowGame();
            Debug.Log("ArmoniaWorldLight / Focus editor desk ready");
            break;
        }
    }

    static void ShowGame()
    {
        var type=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        if(type==null)return;
        var game=EditorWindow.GetWindow(type);
        game.Focus();
        game.maximized=true;
    }
}
