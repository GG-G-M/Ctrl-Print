window.ctrlPrint = {
  print: () => window.print(),
  drop: {
    attach: (element, dotNetRef) => {
      if (!element) return;
      const stop = (e) => { e.preventDefault(); e.stopPropagation(); };
      element.ondragenter = (e) => { stop(e); element.classList.add("dragging"); };
      element.ondragover = (e) => { stop(e); element.classList.add("dragging"); };
      element.ondragleave = (e) => { stop(e); element.classList.remove("dragging"); };
      element.ondrop = (e) => {
        stop(e);
        element.classList.remove("dragging");
        const file = e.dataTransfer && e.dataTransfer.files && e.dataTransfer.files[0];
        if (!file) return;
        if (file.size > 104857600) {
          dotNetRef.invokeMethodAsync("OnDropRejected", "That file is larger than 100 MB.");
          return;
        }
        const reader = new FileReader();
        reader.onload = () => {
          const result = String(reader.result || "");
          const comma = result.indexOf(",");
          dotNetRef.invokeMethodAsync("OnDroppedFile", file.name, comma >= 0 ? result.slice(comma + 1) : "");
        };
        reader.onerror = () => dotNetRef.invokeMethodAsync("OnDropRejected", "Could not read that file.");
        reader.readAsDataURL(file);
      };
    },
    detach: (element) => {
      if (!element) return;
      element.ondragenter = element.ondragover = element.ondragleave = element.ondrop = null;
      element.classList.remove("dragging");
    }
  }
};
