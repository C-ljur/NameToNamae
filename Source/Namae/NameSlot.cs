using System;

namespace Namae
{
    public enum NameCategory
    {
        First,
        Last,
        Nick,
        Animal
    }

    public enum NameGender
    {
        Male,
        Female,
        Unisex
    }

    // Identifies one name collection: what the name attaches to (category) and
    // which pawns can draw it (gender). Together with the spelling it keys every
    // pack entry and every report observation.
    public readonly struct NameSlot : IEquatable<NameSlot>
    {
        public readonly NameCategory Category;
        public readonly NameGender Gender;

        public NameSlot(NameCategory category, NameGender gender)
        {
            Category = category;
            Gender = gender;
        }

        public string Id
        {
            get
            {
                switch (Category)
                {
                    case NameCategory.First:
                        return Gender == NameGender.Male ? "FirstMale" : "FirstFemale";
                    case NameCategory.Last:
                        return "Last";
                    case NameCategory.Nick:
                        return "Nick" + Gender;
                    default:
                        return "Animal" + Gender;
                }
            }
        }

        public bool IsHuman => Category != NameCategory.Animal;

        public bool Equals(NameSlot other)
        {
            return Category == other.Category && Gender == other.Gender;
        }

        public override bool Equals(object obj)
        {
            return obj is NameSlot other && Equals(other);
        }

        public override int GetHashCode()
        {
            return (int)Category * 3 + (int)Gender;
        }

        public override string ToString()
        {
            return Id;
        }
    }
}
