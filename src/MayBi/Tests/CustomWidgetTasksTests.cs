using System;

namespace MayBi;

internal static class CustomWidgetTasksTests
{
    internal static void Run(Action<string,Action> test)
    {
        test("To-do widget task lines preserve open task IDs and flatten text delimiters",()=>
        {
            TaskItem[] tasks=
            [
                new(){Id="done",Text="Finished",Done=true},
                new(){Id="a",Text="Plan\tweek\r\nnow"},
                new(){Id="b",Text="Same title"},
                new(){Id="c",Text="Same title"},
                new(){Id="d",Text=""},
                new(){Id="e",Text="Last shown"},
                new(){Id="f",Text="Beyond capacity"},
            ];
            if(CustomWidgetCard.TaskLines(tasks)!="a\tPlan week  now\nb\tSame title\nc\tSame title\nd\t\ne\tLast shown")
                throw new InvalidOperationException("Unexpected task lines or open task limit.");
            if(CustomWidgetCard.TaskLines([])!=""||CustomWidgetCard.TaskLines([tasks[0]])!="")
                throw new InvalidOperationException("The widget should have no task lines when every task is complete.");
        });
    }
}
