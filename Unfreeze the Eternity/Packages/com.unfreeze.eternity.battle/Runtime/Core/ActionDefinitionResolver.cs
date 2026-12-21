namespace Unfreeze.Eternity.Battle
{
    /// <summary>
    /// Optional content registry hook used by effects that create actions by id (for example
    /// <c>generate.cards</c>). Card/catalog assemblies supply this; the battle core never reads a
    /// database or references the card catalog assembly.
    /// </summary>
    public interface IActionDefinitionResolver
    {
        bool TryResolveActionDefinition(string actionId, out ActionDefinition definition);
    }
}
