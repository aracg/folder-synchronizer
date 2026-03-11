
**questions - sensible assumptions**

- Should it work recursively (synchonize folder tree or only top level files)
    - Yes - exact copy is expected
- always check the content? yes - exact folder contents
- Should file metadata be preserved (crated/updated time, attributes like read-only/hidden) (yes - exact copy)
- add a timeout for the operation?
    - Additional Command line argument ?
- should it throw an error if the destination folder / logs folder is not present?
    - yes
- handle the where source, replica, logs where one is a subdirectory of anther
    - yes, throw an error, need to be independent

**Points to remember while implementing**
- ensure empty dirs are created
- if the file size/modification creation time differs - skip content scan and sync
- Handle paths with larger depth - windows limitations (in tests, production code)
- test on Linux
- streaming for file content comparison

**TODO**
- include file metadata (attributes, LastWriteTime) in sync and integration tests, test data generation
- introduce streaming comparison
- Add safety if something changes on source / replica during the sync?