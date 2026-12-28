namespace Unifesspa.UniPlus.Kernel.Domain.Interfaces;

/// <summary>
/// Os domínios de e-mail institucional. O e-mail do token que vem do gov.br pode ser pessoal, e há atos que só aceitam o institucional.
/// </summary>
public interface IDominiosInstitucionais
{
    bool Contem(string dominio);
}
