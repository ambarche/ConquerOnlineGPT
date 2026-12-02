#include <iostream>
#include <string>
#include <vector>
#include <numeric>
#include <stdexcept>

int main() {
    static_assert(sizeof(void*) == 4, "x86 required");
    const std::vector<int> values{2,3,5,7,11};
    if (std::accumulate(values.begin(), values.end(), 0) != 28) return 1;
    const std::string value = std::string("CCE") + "-x86";
    if (value != "CCE-x86") return 2;
    try { throw std::runtime_error("runtime-smoke"); }
    catch (const std::exception& error) {
        if (std::string(error.what()) != "runtime-smoke") return 3;
    }
    std::cout << "X86 CRT SMOKE PASS: vector, string, exception, iostream\n";
    return 0;
}
