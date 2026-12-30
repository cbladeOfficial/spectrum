async function copyCode(snippet) {
  var textElement = document.getElementById(snippet);
  try {
    await navigator.clipboard.writeText(textElement.textContent);
    alert("Copied code successfully!");
  } catch (err) {
    alert("Failed to copy text!\nError: " + err);
  }
}
