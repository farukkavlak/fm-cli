# Written by tools/release.sh: url and sha256 belong to the release's zip.
class FmCli < Formula
  desc "Play Football Manager 27 from the terminal and over MCP"
  homepage "https://github.com/farukkavlak/fm-cli"
  url "https://github.com/farukkavlak/fm-cli/releases/download/v0.9.7/fm-cli-osx-arm64.zip"
  version "0.9.7"
  sha256 "eb69d533994c9e1246ce052f713989fed2137aede801acbae7cb41d274a532ee"
  license "MIT"

  depends_on arch: :arm64
  depends_on :macos

  def install
    # The package as it is (fmcli, the plugin, BepInEx beside the game); fmcli doctor --install puts BepInEx in place.
    libexec.install Dir["*"]
    bin.install_symlink libexec/"fmcli"
  end

  def caveats
    <<~EOS
      Puts BepInEx and the plugin beside the game, and downloads the language model
      (run it once now and after each upgrade, with the game closed):
        fmcli doctor --install
      Open the game once and save a career before the first: fmcli start
    EOS
  end

  test do
    system bin/"fmcli", "help"
  end
end
