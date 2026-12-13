# Phase 4 — turbine fuel heater

## Scope and implementation order

1. Reserve the specified fuel pressure loss above the minimum turbine delivery
   pressure. Solve expansion and the subsequent pressure loss in Core.
2. Rate the countercurrent exchanger and calculate the area needed to remove
   external heating. Retain the ideal energy ceiling for cases without equipment.
3. Check both models in Dashboard and in the Unity station bridge, including
   one and two trains and both pressure boundaries. Verify the HTML preview.

## Boundary conditions

Use dry single-phase gas. The user must check phase stability, hydrate risk
and equipment constraints. This is steady thermal sizing at a specified point.
Supply positive overall U in W/(m² K), installed area in m² and a fuel-side
pressure drop in Pa for the specified flow. Area and pressure drop can be zero.
Use the same surface basis for U and area. Keep inlet and delivery pressures
absolute. The delivery setpoint is the minimum required by the turbine.
The expander discharge pressure is that setpoint plus the fuel pressure loss.
Reject insufficient inlet pressure. At equality the expander delivers zero work.

Model the fuel pressure loss as an isenthalpic restriction before the exchanger.
Recover the heater inlet temperature at the delivery pressure with AGA8 DETAIL.
Rate the core at that pressure. This lumped model omits distributed pressure
losses, exhaust backpressure and equipment geometry. Re-evaluate U and pressure
loss when changing the equipment or load. A zero installed area still retains
the specified pressure loss.

## Thermal calculation

The [IDAES heat exchanger model](https://idaes-pse.readthedocs.io/en/stable/reference_guides/model_libraries/generic/unit_models/heat_exchanger.html)
documents the countercurrent terminal differences and Q = UA ΔT with log mean
temperature difference. Core uses its differential form to retain variable
fuel heat capacity. The existing AGA8 DETAIL port returns molar h and Cp.
For a trial fuel outlet temperature To before external trim, hot gas at the
section where fuel is at T has temperature

    Th(T) = Texhaust − n [h(To) − h(T)] / Cexhaust
    A(To) = integral from Tin to To of n Cp(T) / (U [Th(T) − T]) dT

Here n is fuel flow in mol/s and Cexhaust is a constant in W/K. Integrate with
composite Simpson refinement until successive areas agree within 1e-8 relative
or report nonconvergence. Bisect To when available surface is insufficient.
An ideal controller limits duty to the phase 3 energy ceiling. Exhaust stack
temperature must remain at or above the fuel target. Trim provides the residual.
Required area is zero for no duty and absent if the exhaust or turbine energy
limit prevents full recovery. No reduction in turbine fuel rate is assumed.

## Reproducible check

Run `dotnet test tests/NaturalGasPipeline.Compression.Tests -c Release --filter FullyQualifiedName~FuelExchangerTests`.
The synthetic phase 3 methane point (9 MW shaft, 0.5 kg/s fuel) with 6 MPa(a)
supply, 4 MPa(a) delivery and 0.2 MPa loss gives 4.2 MPa(a) discharge. At
U = 40 W/(m² K) and 0.2 m², fuel warms from 291.297 K to 293.901 K.
Recovered duty is 3.257 kW, trim 32.563 kW and full area 2.292 m².
The test independently sums 256 local enthalpy increments divided by U and
local log mean difference. It checks both the installed and full areas.
These are synthetic checks, not manufacturer data.

## Follow-up

Obtain geometry or measured pressure and transfer curves, validate the
single-phase envelope, then couple fuel withdrawal to the pipeline mass
balance and evaluate turbine maps before estimating fuel savings.
