namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que a Application já conferiu e o agregado refaz antes de canonicalizar a versão: as cópias que os
/// itens tiram do catálogo, a sigla e o nome das unidades responsáveis das fases e a proteção vigente das
/// exigências. A canonicalização e os gates leem a cópia já refeita.
/// </summary>
/// <param name="CopiasDoCatalogo">A cópia que o catálogo de hoje tem de cada dado, por código.</param>
/// <param name="DadosJaColetados">Os dados que alguma versão publicada coletou, por código ordinal.</param>
/// <param name="UnidadesVivas">A unidade responsável viva de cada unidade citada pelas fases.</param>
public sealed record CopiasDoCongelamento(
    IReadOnlyDictionary<string, CopiaDoItemNoCatalogo> CopiasDoCatalogo,
    IReadOnlySet<string> DadosJaColetados,
    IReadOnlyDictionary<Guid, UnidadeResponsavelSnapshot> UnidadesVivas,
    ProtecaoVigenteDasExigencias ProtecaoVigente,
    MunicipiosConferidosNoGeo MunicipiosDoGeo,
    IReadOnlyDictionary<Guid, PadraoDeArquivoDoTipo> PadroesDeArquivo,
    ConjuntoBasicoRecopiado? ConjuntoBasico = null)
{
    public NomesDosTiposVivos NomesDosTiposVivos { get; init; } = new(new Dictionary<Guid, string>(), new Dictionary<Guid, string>());

    /// <summary>A cópia viva de cada modalidade da convocação que as bancas atendem, pelo código; vazia quando nenhuma banca declara modalidades.</summary>
    public IReadOnlyDictionary<string, ModalidadeDaConvocacaoCopiada> ModalidadesVivas { get; init; } = new Dictionary<string, ModalidadeDaConvocacaoCopiada>();
}

/// <summary>Nomes atuais dos tipos, por id de origem.</summary>
public sealed record NomesDosTiposVivos(IReadOnlyDictionary<Guid, string> Fases, IReadOnlyDictionary<Guid, string> Bancas);
