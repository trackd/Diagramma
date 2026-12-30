// What stands in the editor's shadow root. The icons' places are filled by fillIcons.
export const markup = `
  <div class="editor" hidden>
    <header class="bar">
      <slot name="start"></slot>
      <button id="templates" class="quiet" title="Templates"><svg data-icon="grid"></svg><span class="word">Templates</span></button>
      <button id="open" class="quiet" title="Open a file (.mmd, .mermaid, .txt, .md) or a picture with its Mermaid text (.svg, .png), or drop it on the editor. A Mermaid Live link opens when it is pasted."><svg data-icon="folder"></svg><span class="word">Open</span></button>
      <button id="undo" class="quiet only-icon" aria-label="Undo" title="Undo (Ctrl+Z)" disabled><svg data-icon="undo"></svg></button>
      <button id="redo" class="quiet only-icon" aria-label="Redo" title="Redo (Ctrl+Shift+Z)" disabled><svg data-icon="redo"></svg></button>
      <span class="space"></span>
      <button id="style-open" class="quiet" aria-expanded="false" aria-controls="style" title="Theme, layout, direction and all settings"><svg data-icon="palette"></svg><span class="word">Style</span></button>
      <div id="style" class="style" role="group" aria-label="Style of the diagram">
        <label>Theme <select id="theme" data-config="theme"></select></label>
        <label>Layout <select id="layout" data-config="layout"></select></label>
        <label>Direction <select id="direction"></select></label>
        <button type="button" id="settings-open" class="quiet" title="All settings of this diagram, to search and change"><svg data-icon="sliders"></svg>Settings</button>
      </div>
      <button id="code-toggle" class="quiet" aria-pressed="true" aria-controls="code-pane" title="Show or hide the text of the diagram"><svg data-icon="code"></svg><span class="word">Code</span></button>
      <button id="view" class="quiet only-icon" aria-haspopup="menu" aria-label="Arrange the editor" title="Arrange the editor: where the code, the shapes and the panel stand"><svg data-icon="view"></svg></button>
      <button id="share" class="quiet" aria-haspopup="menu" title="Share: a link, a picture with the link, or HTML" hidden><svg data-icon="link"></svg><span class="word">Share</span></button>
      <button id="export" class="main" title="Export"><svg data-icon="download"></svg><span class="word">Export</span></button>
      <button id="help" class="quiet only-icon" aria-label="Keyboard shortcuts" title="Keyboard shortcuts"><svg data-icon="keyboard"></svg></button>
    </header>
    <div class="tabs" role="tablist" aria-label="What to show">
      <button role="tab" id="tab-code" aria-controls="code-pane" aria-selected="false" tabindex="-1">Mermaid</button>
      <button role="tab" id="tab-csharp" aria-controls="code-pane" aria-selected="false" tabindex="-1">C#</button>
      <button role="tab" id="tab-drawing" aria-controls="drawing-pane" aria-selected="true">Drawing</button>
    </div>
    <div id="work" class="work" data-tab="drawing">
      <section id="code-pane" class="code-pane" aria-label="Code">
        <div class="pane-head">
          <span id="code-title" class="pane-title">Mermaid</span>
          <div id="code-views" class="switch" role="group" aria-label="Show the diagram as">
            <button type="button" data-view="mermaid" aria-pressed="true" title="The Mermaid text">Mermaid</button>
            <button type="button" data-view="csharp" aria-pressed="false" title="The C# program that builds this diagram">C#</button>
            <button type="button" data-view="both" aria-pressed="false" title="Mermaid above, C# below">Both</button>
          </div>
          <slot name="code"></slot>
          <span class="space"></span>
          <button id="find-open" class="quiet only-icon" aria-label="Find" title="Find (Ctrl+F)"><svg data-icon="search"></svg></button>
        </div>
        <form id="find" class="find" role="search" hidden>
          <input id="find-text" type="text" aria-label="Find in the code" placeholder="Find" autocomplete="off" spellcheck="false">
          <output id="find-count" class="faint"></output>
          <button type="button" id="find-before" class="quiet only-icon" aria-label="Previous"><svg data-icon="up"></svg></button>
          <button type="submit" class="quiet only-icon" aria-label="Next"><svg data-icon="down"></svg></button>
          <button type="button" id="find-close" class="quiet only-icon" aria-label="Close find"><svg data-icon="close"></svg></button>
        </form>
        <div id="code" class="code">
          <div class="gutter" aria-hidden="true"><div class="gutter-lines"></div></div>
          <div class="paper">
            <div class="ink" aria-hidden="true"><div class="ink-lines"></div></div>
            <textarea id="source" aria-label="Mermaid source" aria-describedby="source-hint" aria-autocomplete="list" wrap="off" spellcheck="false" autocapitalize="off" autocomplete="off" autocorrect="off"></textarea>
          </div>
          <div class="code-tip" role="tooltip" hidden></div>
          <div class="code-fixes" role="group" aria-label="Corrections for this line" hidden></div>
          <div id="suggestions" class="suggestions" role="listbox" aria-label="Suggestions" hidden></div>
          <form id="new-id" class="new-id" hidden>
            <label for="new-id-text">New id</label>
            <input id="new-id-text" type="text" aria-describedby="new-id-hint" autocapitalize="off" autocomplete="off" autocorrect="off" spellcheck="false">
            <output id="new-id-hint" class="new-id-hint"></output>
          </form>
        </div>
        <p id="source-hint" class="hidden-text">Tab indents. Press Escape and then Tab to leave the code. In a line with a mistake, Control and full stop goes to its corrections. Suggestions come while typing, or with Control and Space: the down arrow goes to them. F2 gives the id at the caret another name.</p>
        <details id="problems" class="problems" hidden>
          <summary><span id="problem-count"></span></summary>
          <ol id="problem-list"></ol>
        </details>
        <section id="csharp" class="csharp" aria-label="C#">
          <div class="csharp-head">
            <span class="faint">Builds this diagram and follows every change. Read only.</span>
            <span class="space"></span>
            <button type="button" id="csharp-copy" class="main" title="Copy the C#" disabled><svg data-icon="copy"></svg>Copy</button>
            <button type="button" id="csharp-save" class="quiet only-icon" aria-label="Save as .cs" title="Save as .cs, then: dotnet run --file diagram.cs (.NET 10 SDK)" disabled><svg data-icon="download"></svg></button>
            <button type="button" id="csharp-open" class="quiet only-icon" aria-label="Open C# in editor" title="Open C# in editor" disabled hidden><svg data-icon="open"></svg></button>
          </div>
          <p id="csharp-message" class="csharp-message" role="status" hidden></p>
          <details id="csharp-notes" class="csharp-notes" hidden><summary></summary><ul></ul></details>
          <div id="csharp-code" class="csharp-code" tabindex="0" role="region" aria-label="C# code"><div class="csharp-sheet"><pre class="csharp-numbers" aria-hidden="true"></pre><div class="csharp-marks" aria-hidden="true"></div><pre class="csharp-ink"><code></code></pre></div></div>
        </section>
      </section>
      <div id="split" class="split" role="separator" aria-orientation="vertical" aria-label="Width of the code" aria-valuemin="20" aria-valuemax="75" aria-valuenow="38" tabindex="0"></div>
      <section id="drawing-pane" class="drawing-pane" aria-label="Drawing">
        <div id="palette" class="palette" role="toolbar" aria-label="Add to the diagram" aria-orientation="vertical" hidden></div>
        <div id="stage" class="stage" tabindex="0" role="application" aria-label="Drawing" aria-describedby="stage-hint">
          <div class="drawing-holder"></div>
          <svg class="marks" aria-hidden="true"></svg>
          <div id="handles"></div>
          <div id="tools" class="tools" role="toolbar" aria-label="Selected element" hidden></div>
          <div id="empty" class="empty" hidden></div>
        </div>
        <p id="stage-hint" class="hidden-text">Arrow keys move between elements, F2 renames, Enter does too or adds one beside in a tree or a plan, Tab adds a connected element or one inside or behind, Alt with an arrow moves a line of a chart or a tree, Delete deletes, Escape lets go.</p>
        <div class="side">
          <section id="diagram-panel" class="diagram-panel" aria-label="Diagram" hidden><strong id="diagram-type">Diagram</strong></section>
          <aside id="details" class="details" aria-label="Selected element" hidden></aside>
        </div>
        <div class="foot">
          <span id="status" class="status"></span>
          <span class="space"></span>
          <div class="zoom" role="group" aria-label="Zoom">
            <button id="zoom-out" class="quiet only-icon" aria-label="Zoom out" title="Zoom out (-)"><svg data-icon="minus"></svg></button>
            <button id="zoom-full" class="quiet zoom-value" title="Full size (0)" aria-label="Full size">100%</button>
            <button id="zoom-in" class="quiet only-icon" aria-label="Zoom in" title="Zoom in (+)"><svg data-icon="plus"></svg></button>
            <button id="zoom-fit" class="quiet only-icon" aria-label="Fit the drawing" title="Fit (1)"><svg data-icon="fit"></svg></button>
          </div>
        </div>
      </section>
      <div id="dock" class="dock" aria-hidden="true" hidden></div>
    </div>
    <div id="drop-here" class="drop-here" aria-hidden="true" hidden>Drop the file to open its diagram</div>
  </div>
  <div id="menu" class="menu" hidden></div>
  <div id="say" class="hidden-text" role="status"></div>
  <div id="toast" class="toast" role="status" hidden></div>

  <dialog id="gallery" class="gallery" aria-labelledby="gallery-title">
    <div class="dialog-head">
      <h2 id="gallery-title">Templates</h2>
      <input id="gallery-search" type="search" placeholder="Search" aria-label="Search templates" autocomplete="off">
      <button class="quiet only-icon" data-close aria-label="Close"><svg data-icon="close"></svg></button>
    </div>
    <div class="gallery-body">
      <div id="gallery-types" class="gallery-types" role="group" aria-label="Type"></div>
      <div id="gallery-list" class="gallery-list" role="list" aria-label="Templates"></div>
    </div>
  </dialog>

  <dialog id="export-dialog" class="export" aria-labelledby="export-title">
    <div class="dialog-head">
      <h2 id="export-title">Export</h2>
      <span class="space"></span>
      <button class="quiet only-icon" data-close aria-label="Close"><svg data-icon="close"></svg></button>
    </div>
    <div class="export-body">
      <div id="export-kinds" class="export-kinds" role="tablist" aria-label="Format" aria-orientation="vertical"></div>
      <div id="export-panel" class="export-panel" role="tabpanel"></div>
    </div>
  </dialog>

  <dialog id="settings" class="settings" aria-labelledby="settings-title">
    <div class="dialog-head">
      <h2 id="settings-title">Settings</h2>
      <input id="settings-search" type="search" placeholder="Search" aria-label="Search settings" autocomplete="off">
      <button class="quiet only-icon" data-close aria-label="Close"><svg data-icon="close"></svg></button>
    </div>
    <label class="settings-only"><input type="checkbox" id="settings-changed"><span>Only those that are set</span><output id="settings-count" class="faint"></output></label>
    <div id="settings-list" class="settings-list"></div>
  </dialog>

  <dialog id="keys" class="keys" aria-labelledby="keys-title">
    <div class="dialog-head">
      <h2 id="keys-title">Keyboard shortcuts</h2>
      <span class="space"></span>
      <button class="quiet only-icon" data-close aria-label="Close"><svg data-icon="close"></svg></button>
    </div>
    <div id="keys-list" class="keys-list"></div>
  </dialog>
`;
