namespace UnattendLocal.Core;

internal static class PeAnswerStaging
{
    internal const string Preflight = """
        rem UnattendLocal answer file preflight
        if exist "%XML_FILE%\" call :fail "The answer file path is a directory. No disk was formatted."
        if not exist "%XML_FILE%" call :fail "The answer file is missing. No disk was formatted."
        for %%I in ("%XML_FILE%") do if "%%~zI"=="0" call :fail "The answer file is empty. No disk was formatted."
        copy /y /b "%XML_FILE%" "X:\UL-answer.xml" >nul 2>&1 || call :fail "Cannot read or stage the answer file. No disk was formatted."
        if not exist "X:\UL-answer.xml" call :fail "The staged answer file is missing. No disk was formatted."
        for %%I in ("X:\UL-answer.xml") do if "%%~zI"=="0" call :fail "The answer file is empty. No disk was formatted."
        rem UnattendLocal answer file preflight end
        """;

    internal const string Install = """
        rem UnattendLocal answer file install
        call :print "Copying staged answer file to target disk"
        if not exist "W:\Windows\Panther\" mkdir "W:\Windows\Panther"
        if not exist "W:\Windows\Panther\" call :fail "Cannot create the target Panther directory."
        if exist "W:\Windows\Panther\unattend.xml\" call :fail "The target answer file path is a directory."
        copy /y /b "X:\UL-answer.xml" "W:\Windows\Panther\unattend.xml" >nul 2>&1 || call :fail "Cannot install the staged answer file."
        if not exist "W:\Windows\Panther\unattend.xml" call :fail "The target answer file is missing."
        for %%I in ("W:\Windows\Panther\unattend.xml") do if "%%~zI"=="0" call :fail "The target answer file is empty."
        rem UnattendLocal answer file install end
        """;

    internal static string MoveBeforeBoot(string script)
    {
        const string boot = "call :print \"Making system partition bootable\"";
        const string oldCopy = """
            call :print "Copying answer file to target disk"
            mkdir W:\Windows\Panther
            copy "%XML_FILE%" W:\Windows\Panther\unattend.xml
            """;
        string oldBlock = oldCopy.ReplaceLineEndings("\r\n") + "\r\n\r\n";
        int bootIndex = script.IndexOf(boot, StringComparison.Ordinal);
        int copyIndex = script.IndexOf(oldBlock, StringComparison.Ordinal);
        if (bootIndex < 0 || copyIndex <= bootIndex ||
            script.IndexOf(oldBlock, copyIndex + oldBlock.Length, StringComparison.Ordinal) >= 0)
            throw new InvalidOperationException("Unexpected PE answer file copy structure.");

        return script.Remove(copyIndex, oldBlock.Length)
            .Insert(bootIndex, Install.ReplaceLineEndings("\r\n") + "\r\n\r\n");
    }
}
