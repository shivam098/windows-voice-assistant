using VoiceAssistant.App.UI;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace VoiceAssistant.App.Tests;

public class BeforeRenders
{
    [Fact]
    public void Current_page()
    {
        Sta.Run(() =>
        {
            var now = DateTimeOffset.Now;
            PageRenderer.Save(PageRenderer.Host(new IdeasPage(BoardScenes.Mixed(now)), PageRenderer.Default), "mixed-default");
            PageRenderer.Save(PageRenderer.Host(new IdeasPage(BoardScenes.Mixed(now)), PageRenderer.Minimum), "mixed-minimum");
            PageRenderer.Save(PageRenderer.Host(new IdeasPage(BoardScenes.Empty(now)), PageRenderer.Default), "empty-default");
            PageRenderer.Save(PageRenderer.Host(new IdeasPage(BoardScenes.Empty(now)), PageRenderer.Minimum), "empty-minimum");
            PageRenderer.Save(PageRenderer.Host(new IdeasPage(BoardScenes.Many(now)), PageRenderer.Default), "many-default");
        });
    }
}
