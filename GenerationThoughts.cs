// Approach 1: Reverse Engineering
// 1. Generate the exit first
// 2. Make a valid solution path of N moves (dependent on difficulty maybe?)
// 3. Build walls around the solution path
// 4. Place a key somewhere along the path
// 5. Spawn player at path start
// 6. Validate with solver
//
// Approach 2: Random + Solver
// 1. Randomly Generate walls, player, and key
// 2. Run the solver
// 3. If solvable, run the puzzle like per
// 4. If not solvable, generate randomly again
// 5. Difficulty could change the size of the puzzle instead of necessarily the amount of moves needed maybe?
//
//
// Both rely on the solver anyways
//

// Improved Version of curren approach 1:
// 
//    - Explore all reachable states
//    - Check each state is still solvable
//    - Reject puzzle if any state is a dead-end

// Approach 3: Hybrid (Recommended)
// 1. Generate a valid solution path (like Approach 1)
// 2. Place key along the path
// 3. Add random walls / variation around the path (like Approach 2)
// 4. Ensure all floor tiles are connected
// 5. Validate with solver
// 6. Validate all reachable states are solvable 
// 7. Accept or regenerate
