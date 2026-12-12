using NUnit.Framework;
using PinballRpg.Core;

namespace PinballRpg.Tests
{
    public class AbilityTests
    {
        [Test]
        public void ComboDamage_AppliesOnlyFromThreshold()
        {
            var party = new[] { new Ability(AbilityKind.ComboDamage, 0.2f, 30) };
            Assert.That(AbilityRules.DamageMultiplier(party, 29, false, false), Is.EqualTo(1f).Within(1e-5));
            Assert.That(AbilityRules.DamageMultiplier(party, 30, false, false), Is.EqualTo(1.2f).Within(1e-5));
        }

        [Test]
        public void DamageBonuses_AddUpAcrossTheParty()
        {
            var party = new[]
            {
                new Ability(AbilityKind.PowerDamage, 0.25f),
                new Ability(AbilityKind.BossDamage, 0.15f),
                new Ability(AbilityKind.ComboDamage, 0.1f, 10),
            };
            Assert.That(AbilityRules.DamageMultiplier(party, 0, false, false), Is.EqualTo(1f).Within(1e-5));
            Assert.That(AbilityRules.DamageMultiplier(party, 0, true, false), Is.EqualTo(1.25f).Within(1e-5));
            Assert.That(AbilityRules.DamageMultiplier(party, 12, true, true), Is.EqualTo(1.5f).Within(1e-5));
            Assert.That(AbilityRules.DamageMultiplier(null, 99, true, true), Is.EqualTo(1f));
        }

        [Test]
        public void DamageReduction_StacksButHasAFloor()
        {
            Assert.That(AbilityRules.DamageTakenMultiplier(new[] { new Ability(AbilityKind.DamageReduction, 0.15f) }),
                Is.EqualTo(0.85f).Within(1e-5));
            var lots = new[]
            {
                new Ability(AbilityKind.DamageReduction, 0.5f),
                new Ability(AbilityKind.DamageReduction, 0.5f),
            };
            Assert.That(AbilityRules.DamageTakenMultiplier(lots), Is.EqualTo(AbilityRules.MinDamageTaken).Within(1e-5));
        }

        [Test]
        public void OwnGaugeAbilities_OnlyAffectTheirKind()
        {
            Assert.That(AbilityRules.GaugeGain(new Ability(AbilityKind.GaugeBoost, 0.3f)), Is.EqualTo(1.3f).Within(1e-5));
            Assert.That(AbilityRules.GaugeGain(new Ability(AbilityKind.PowerDamage, 0.3f)), Is.EqualTo(1f));
            Assert.That(AbilityRules.StartingGauge(new Ability(AbilityKind.StartCharged, 0.5f)), Is.EqualTo(0.5f).Within(1e-5));
            Assert.That(AbilityRules.StartingGauge(new Ability(AbilityKind.StartCharged, 3f)), Is.EqualTo(1f));
            Assert.That(AbilityRules.StartingGauge(new Ability(AbilityKind.GaugeBoost, 0.5f)), Is.EqualTo(0f));
        }
    
        [Test]
        public void LeaderAbility_JoinsThePartyAndScalesHpAndAttack()
        {
            var passives = new[] { new Ability(AbilityKind.PartyHp, 0.1f), new Ability(AbilityKind.None, 0f) };
            var inEffect = AbilityRules.InEffect(passives, new Ability(AbilityKind.PartyHp, 0.2f));
            Assert.That(inEffect.Count, Is.EqualTo(3));
            Assert.That(AbilityRules.HpMultiplier(inEffect), Is.EqualTo(1.3f).Within(1e-5));
            Assert.That(AbilityRules.AttackMultiplier(inEffect), Is.EqualTo(1f));
            Assert.That(AbilityRules.InEffect(passives, default).Count, Is.EqualTo(2));
        }
    }
}
