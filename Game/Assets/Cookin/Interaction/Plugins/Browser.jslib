mergeInto(LibraryManager.library, {
  // Gives the person a text file as a normal browser download.
  CookinDownload: function (name, text) {
    var link = document.createElement("a");
    link.href = URL.createObjectURL(new Blob([UTF8ToString(text)], { type: "text/plain;charset=utf-8" }));
    link.download = UTF8ToString(name);
    link.click();
    setTimeout(function () { URL.revokeObjectURL(link.href); }, 10000);
  }
});
