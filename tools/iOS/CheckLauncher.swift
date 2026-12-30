import AppKit
import WebKit
import Foundation

// Run the app's CSS on native WebKit against an offline home-page fixture.
// Keep a single document while resizing to catch stale media/container queries.
// Run from the repository root with xcrun swift tools/iOS/CheckLauncher.swift.
let markup = """
<!doctype html><html lang="en" class="android"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover"><link rel=stylesheet href="app.css"><link rel=stylesheet href="phone.css"><style>.android{--sb:24px}.m-cover{background:#997047}</style><body>
<div id="app"><div class="body m-app"><main class="main" tabindex="-1"><section class="m-page m-home">
<div class="m-first"><div class="m-cover"><div class="shade"></div><span class=logo>Triforge</span><div class=on><span class=hello>Good morning</span><h1><button>Example profile</button></h1><small>1 h 20 m</small></div></div>
<div class=m-go><button class=play>Play</button><p class=cont>Continue from <b>Slot 1</b></p></div></div>
<div class="m-body m-two"><div><h2>Your profiles</h2><div class=m-lines><button class=m-line><span class=tx><b>Example profile</b><small>Last played today</small></span></button><button class=m-line><span class=tx><b>A longer profile name to test text wrapping</b><small>Last played yesterday</small></span></button></div><div class=m-duo><button class=btn>New profile</button><button class=btn>Import</button></div></div>
<div><h2>News</h2><div class=m-lines><button class=m-line><span class=tx><b>Update available</b><small>Read the release notes</small></span></button></div></div></div>
</section></main>
<nav class=nav aria-label=Pages><button class=on><span>Home</span></button><button><span>Mods</span></button><button><span>Game data</span></button><button><span>Settings</span></button></nav></div></div></body></html>
"""
let sizes = [(382,678),(410,634),(466,678),(626,890),(890,626),(820,606),(808,606),(780,604),
             (700,550),(646,448),(570,422),(558,422),(420,560),(352,368),(466,678),(626,890),(890,626)]
let check = """
(() => {
 const $ = s => document.querySelector(s)
 const rect = s => $(s).getBoundingClientRect()
 const w = innerWidth, h = innerHeight
 const nav = rect('.nav'), main = rect('.main'), page = rect('.m-page')
 const rail = nav.x < main.x, split = rect('.m-go').x > rect('.m-cover').x
 const lists = rect('.m-two > div + div').x > rect('.m-two > div').x
 let errors = []
 if (nav.right>w+1||nav.bottom>h+1||main.right>w+1||main.bottom>h+1) errors.push('frame')
 if ($('.main').scrollWidth>$('.main').clientWidth+1) errors.push('horizontal overflow')
 if (rail!==(w>=570&&w/h>=1.1||w>=820)) errors.push('navigation')
 if (split!==(page.width>=510)) errors.push('banner')
 if (lists!==(page.width>=608)) errors.push('columns')
 for (let b of document.querySelectorAll('button')) {
   if (b.scrollWidth>b.clientWidth+1||b.getBoundingClientRect().height<15) errors.push('clipped '+b.textContent)
 }
 return [w,h,rail?'rail':'tabs',split?'split':'stack',lists?'two':'one',errors.join(',')||'OK'].join(' ')
})()
"""

final class Probe: NSObject, WKNavigationDelegate {
    var index = 0
    var errors = 0
    let web = WKWebView(frame: NSRect(x:0,y:0,width:440,height:720))
    func start() throws {
        let styles = try ["app.css", "phone.css", "phone-ios.css"].map { name in
            try String(contentsOfFile: "src/Triforge.Launcher/ui/" + name, encoding: .utf8)
        }.joined(separator:"\n")
        let html = markup.replacingOccurrences(of: "<link rel=stylesheet href=\"app.css\"><link rel=stylesheet href=\"phone.css\">", with: "<style>\(styles)</style>")
        web.navigationDelegate = self
        web.loadHTMLString(html, baseURL: nil)
    }
    func webView(_ webView: WKWebView, didFinish navigation: WKNavigation!) { step() }
    func step() {
        if index == sizes.count {
            print("Checked \(index) sizes, \(errors) failures")
            exit(errors == 0 ? 0 : 1)
        }
        let (w,h) = sizes[index]
        web.setFrameSize(NSSize(width:w,height:h))
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.20) {
            self.web.evaluateJavaScript(check) { result, error in
                let out = result as? String ?? String(describing:error)
                print(out)
                if !out.hasPrefix("\(w) \(h) ") || !out.hasSuffix(" OK") { self.errors += 1 }
                self.index += 1
                self.step()
            }
        }
    }
}
let app = NSApplication.shared
app.setActivationPolicy(.accessory)
let probe = Probe()
try probe.start()
DispatchQueue.main.asyncAfter(deadline: .now()+35) { print("WebKit did not finish"); exit(2) }
app.run()
