**folder-synchronizer**

C# tool for one-way folder synchronization

**design decisions**
- (Windows) ReadOnly attribute from source is cleared on copy, so synced files won't have this attribute on the replica.
    - On the other hand, if a file on the replica has ReadOnly attribute set (outside the sync), it won't be removed or modified by the sync - synchronization will skip it logging an error or fail (depending on `--quit-on-error` flag presence)
- metadata Last Write Time is synced, others timestamps are ignored
- file / folder name comparisons are case-sensitive only on Linux