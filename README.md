# folder-synchronizer

C# tool for one-way folder synchronization

# design decisions
- (Windows) ReadOnly attribute is cleared on copy
- metadata timestamps is not synced
- file / folder name comparisons are case-sensitive only on Linux