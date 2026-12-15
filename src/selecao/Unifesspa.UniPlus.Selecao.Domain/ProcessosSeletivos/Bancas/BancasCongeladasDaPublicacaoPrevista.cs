namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma banca que publica, como a versão congelada a guardou: a chave declarada e a identidade que ela citava, ausente quando a banca já tinha sido retirada.</summary>
public sealed record BancaQuePublicaCongelada(ChaveLocal Chave, Guid? Id);

/// <summary>
/// As bancas que uma publicação prevista citava quando a versão foi congelada: a banca responsável e a lista das que publicam, na
/// ordem. A identidade acompanha a chave e fica ausente quando a banca não existia mais no processo.
/// </summary>
/// <param name="ResponsavelChave">A chave da banca responsável, quando indicada.</param>
/// <param name="ResponsavelId">A identidade da banca responsável; só existe quando a chave existe.</param>
/// <param name="QuePublicam">As bancas que publicam, na ordem da lista.</param>
public sealed record BancasCongeladasDaPublicacaoPrevista(string? ResponsavelChave, Guid? ResponsavelId, IReadOnlyList<BancaQuePublicaCongelada> QuePublicam)
{
    public static BancasCongeladasDaPublicacaoPrevista Nenhuma { get; } = new(null, null, []);

    /// <summary>Recusa a identidade da banca responsável sem chave, estado que nenhuma gravação produz.</summary>
    internal BancasCongeladasDaPublicacaoPrevista Conferida()
    {
        if (ResponsavelId is not null && ResponsavelChave is null)
        {
            throw new InvalidOperationException("A identidade da banca responsável não existe sem a chave.");
        }

        return this;
    }
}
