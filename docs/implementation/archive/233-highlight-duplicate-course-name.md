# Highlight Duplicate Course Names in the Add Dialog

1. Trace the course-add dialog and compare submitted names with existing courses using the same case-insensitive, trimmed matching semantics as persisted names. Verify: the duplicate check runs before the add command.
2. Keep the dialog open and mark the course-name input with the theme error brush when a duplicate is submitted; clear the error styling once the text is no longer duplicated. Verify: blank-name behavior remains unchanged and a distinct name can be added.
3. Build the Windows app. Verify: the change compiles and is limited to the course-add dialog.
