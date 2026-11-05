# KinetiAero

This project will become a desktop application users can install and use to design and test aircraft accurately and with a helpful visual interface.

My personal goal with this project is to bridge the gap between my game development experience and my interest in aerospace engineering. I also hope to see how I grow technically and personally over the course of this project and how others use this software.

yayyyy :D

## SI Units

| Property | Symbol | Unit |
| :--- | :---: | :--- |
| **Distance** | $\mathbf{d}$ | Meters (m) |
| **Mass** | $\mathbf{m}$ | Kilograms (kg) |
| **Time** | $\mathbf{t}$ | Seconds (s) |
| **Temperature** | $\mathbf{T}$ | Kelvin (K) |
| **Velocity** | $\mathbf{v}$ | Meters per second (m/s) |
| **Force** | $\mathbf{f}$ | Newtons (N) |
| **Area** | $\mathbf{S}$ | Square meters (m²) |
| **Density** | $\mathbf{\rho}$ | Kilograms per cubic meter (kg/m³) |
| **Pressure** | $\mathbf{P}$ | Pascals (Pa) |

## Constants

| Constant | Symbol | Value | Description |
| :--- | :---: | :--- | :--- |
| **Gravitational Acceleration** | $g$ | $9.80665 \text{ m/s}^2$ | Earth's gravitational constant in $m/s^2$. |
| **Adiabatic Index** | $\gamma$ | $1.4$ | Ratio of a gas's heat capacity at constant pressure to its heat capacity at constant volume. |
| **Sea Level Density** | $\rho_0$ | $1.225 \text{ kg/m}^3$ | Atmospheric density at sea level. |
| **Sea Level Pressure** | $P_0$ | $101325 \text{ Pa}$ | Atmospheric pressure at sea level in Pascals. |
| **Sea Level Temperature** | $T_0$ | $288.15 \text{ K}$ | Standard temperature at sea level in Kelvin ($15^\circ\text{C}$). |
| **Temperature Lapse Rate** | $L$ | $0.0065 \text{ K/m}$ | Approximation for how much temperature decreases per meter of altitude gained. |
| **Molar Mass of Air** | $M$ | $0.0289644 \text{ kg/mol}$ | The molar mass of dry air. |
| **Universal Gas Constant** | $R$ | $8.31445 \text{ J/(K}\cdot\text{mol)}$ | The universal gas constant used in the Ideal Gas Law. |

## References

### Interpolation Use-Case Reference Table

| Interpolation Type | Use-Case |
| :--- | :--- |
| **Linear** | Cabins/Cylinders |
| **Quadratic Bezier** | Nose cones/Bulges |
| **Catmull-Rom Spline** | Tails/Tapers |

### Korn Factor Reference Table

| Airfoil Type | Korn Factor |
| :--- | :--- |
| **Basic** | 0.80 - 0.85 |
| **Conventional** | 0.87 |
| **Advanced Conventional** | 0.90 - 0.92 |
| **Supercritical (modern)** | 0.95 - 1.05 |
