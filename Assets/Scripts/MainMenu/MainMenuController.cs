using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public class MainMenuController : MonoBehaviour
{

    [Header("Menus")]
    public GameObject loadingScreen;
    public GameObject mainMenuScreen;
    public GameObject settingsScreen;

    [Header("Button animations")]
    public Animator animator;
    public RectTransform player, lButton, rButton;
    public Animator playerAnimator;
    public Image playerImage;
    public SpriteRenderer playerRenderer;

    public float moveSpeed;

    [Header("Loading animations")]
    public Slider slider;

    private Vector2 lastPos;

    public void _Start()
    {
        lastPos = player.anchoredPosition;
        StartCoroutine(LoadAsynchrously());

    }

    public void Update()
    {
        Vector2 mousePos = Mouse.current.position.ReadValue() - (Vector2)(gameObject.GetComponent<RectTransform>().position);

        float cursorX = Mathf.Clamp(mousePos.x, lButton.anchoredPosition.x, rButton.anchoredPosition.x);

        Vector2 movePos = new Vector2(cursorX, player.anchoredPosition.y);

        player.anchoredPosition = Vector2.Lerp(player.anchoredPosition, movePos, moveSpeed * Time.deltaTime);
        
        float currentSpeed = (player.anchoredPosition -  lastPos).magnitude / Time.deltaTime;
        float horizontalSpeed = (player.anchoredPosition - lastPos).x / Time.deltaTime;
        playerAnimator.SetFloat("Speed", currentSpeed / 900f);
        playerAnimator.SetFloat("Horizontal", horizontalSpeed / 900f);
        lastPos = player.anchoredPosition;

        playerImage.sprite = playerRenderer.sprite;
    }

    public void Quit()
    {
        Application.Quit();
    }

    public void Settings()
    {
        settingsScreen.SetActive(true);
        mainMenuScreen.SetActive(false);
    }

    public void Return()
    {
        settingsScreen.SetActive(false);
        mainMenuScreen.SetActive(true);
    }

    IEnumerator LoadAsynchrously()
    { 
        AsyncOperation operation = SceneManager.LoadSceneAsync("SampleScene");

        loadingScreen.SetActive(true);
        mainMenuScreen.SetActive(false);

        while (!operation.isDone)
        {
            float progress = Mathf.Clamp01(operation.progress / .9f);

            slider.value = progress;

            yield return null;
        }

    }

}
