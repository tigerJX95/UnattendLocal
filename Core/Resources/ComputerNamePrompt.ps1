Add-Type -AssemblyName 'Microsoft.VisualBasic';
function Test-ComputerName {
	[CmdletBinding()]
	param(
		[string]
		$Value
	);
	
	if( [string]::IsNullOrWhiteSpace( $Value ) ) {
		return $false;
	}
	
	if( $Value.Length -gt 15 ) {
		return $false;
	}
	
	if( $Value -match '\s' ) {
		return $false;
	}
	
	if( $Value -match '^\d+$' ) {
		return $false;
	}

	if( $Value.IndexOfAny( '{|}~[\]^'':;<=>?@!"#$%`()+/.,*&'.ToCharArray() ) -gt -1 ) {
		return $false;
	}
	
	return $true;
}
$uiLanguage = ( Get-UICulture ).Name;
if( $uiLanguage -match '^(?:zh-CN|zh-SG|zh-Hans(?:-.+)?)$' ) {
	$title = '计算机名';
	$prompt = '请输入有效的计算机名：';
	$invalid = '“{0}”不是有效的计算机名。';
} elseif( $uiLanguage -match '^(?:zh-TW|zh-HK|zh-MO|zh-Hant(?:-.+)?)$' ) {
	$title = '電腦名稱';
	$prompt = '請輸入有效的電腦名稱：';
	$invalid = '「{0}」不是有效的電腦名稱。';
} elseif( $uiLanguage -match '^ja(?:-|$)' ) {
	$title = 'コンピューター名';
	$prompt = '有効なコンピューター名を入力してください。';
	$invalid = '「{0}」は有効なコンピューター名ではありません。';
} elseif( $uiLanguage -match '^ko(?:-|$)' ) {
	$title = '컴퓨터 이름';
	$prompt = '올바른 컴퓨터 이름을 입력하세요.';
	$invalid = '“{0}”은(는) 올바른 컴퓨터 이름이 아닙니다.';
} elseif( $uiLanguage -match '^id(?:-|$)' ) {
	$title = 'Nama komputer';
	$prompt = 'Masukkan nama komputer yang valid:';
	$invalid = '“{0}” bukan nama komputer yang valid.';
} else {
	$title = 'Computer name';
	$prompt = 'Enter a valid computer name:';
	$invalid = "'{0}' is not a valid computer name.";
}
$candidate = '';
while( $true ) {
	$candidate = [Microsoft.VisualBasic.Interaction]::InputBox( $prompt, $title, $candidate );
	if( Test-ComputerName -Value $candidate ) {
		return $candidate;
	} else {
		[Microsoft.VisualBasic.Interaction]::MsgBox( ( $invalid -f $candidate ), 'Critical, OkOnly', $title ) | Out-Null;
	}
}
