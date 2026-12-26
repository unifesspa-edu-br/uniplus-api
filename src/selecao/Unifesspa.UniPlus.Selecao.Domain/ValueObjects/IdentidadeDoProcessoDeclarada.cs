namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

/// <summary>
/// De quem é o processo: de onde vêm os candidatos, o identificador legível, o tipo e a unidade que o administra. A declaração que
/// vem de um documento de rascunho pode estar sem o tipo, sem a unidade administradora ou com a origem dos candidatos ausente:
/// a identificação incompleta existe como declaração, e a regra de completude a recusa ao publicar.
/// </summary>
public sealed class IdentidadeDoProcessoDeclarada
{
    /// <summary>O campo do nome do processo, pelo nome que o documento da configuração lhe dá.</summary>
    public const string CampoDoNome = "identificacao.nome";

    /// <summary>O campo do tipo de processo, pelo nome que o documento da configuração lhe dá.</summary>
    public const string CampoDoTipoDeProcesso = "identificacao.tipoProcessoCodigo";

    /// <summary>O campo da unidade administradora, pelo nome que o documento da configuração lhe dá.</summary>
    public const string CampoDaUnidadeAdministradora = "identificacao.unidadeAdministradoraCodigo";

    /// <summary>O campo da origem dos candidatos, pelo nome que o documento da configuração lhe dá.</summary>
    public const string CampoDaOrigemDosCandidatos = "identificacao.origemCandidatos";

    /// <summary>O campo da localidade que rege a contagem dos prazos, pelo nome que o documento da configuração lhe dá.</summary>
    public const string CampoDaLocalidade = "identificacao.localidadeCodigoIbge";

    /// <summary>O campo do identificador legível, pelo nome que o documento da configuração lhe dá.</summary>
    public const string CampoDoIdentificadorLegivel = "identificacao.identificadorLegivel";

    /// <summary>O campo da convenção de contagem dos prazos, pelo nome que o documento da configuração lhe dá.</summary>
    public const string CampoDaConvencaoDeContagem = "identificacao.algoritmoContagemPrazo";

    private IdentidadeDoProcessoDeclarada()
    {
    }

    internal IdentidadeDoProcessoDeclarada(
        string? nome,
        OrigemCandidatos? origemCandidatos,
        IdentificadorLegivel? identificadorLegivel,
        TipoProcessoSnapshot? tipoProcesso,
        UnidadeAdministradoraSnapshot? unidadeAdministradora)
    {
        Nome = nome;
        OrigemCandidatos = origemCandidatos;
        IdentificadorLegivel = identificadorLegivel;
        TipoProcesso = tipoProcesso;
        UnidadeAdministradora = unidadeAdministradora;
    }

    /// <summary>O nome do processo como o documento o traz; a leitura o copia, sem conferi-lo.</summary>
    public string? Nome { get; private set; }

    public OrigemCandidatos? OrigemCandidatos { get; private set; }

    public IdentificadorLegivel? IdentificadorLegivel { get; private set; }

    public TipoProcessoSnapshot? TipoProcesso { get; private set; }

    public UnidadeAdministradoraSnapshot? UnidadeAdministradora { get; private set; }

    public string? TipoDeAtoDeReferenciaDaAnalise { get; internal init; }

    /// <summary>
    /// A identidade completa, para quem lê um processo que já passou pela conferência. Faltar qualquer dos cinco campos é defeito de
    /// quem chama, e não recusa a um cliente: a completude os exige antes de o processo ser gravado.
    /// </summary>
    /// <exception cref="InvalidOperationException">Falta algum dos campos da identidade.</exception>
    public IdentidadeDoProcessoConferida Conferida() =>
        string.IsNullOrWhiteSpace(Nome) || OrigemCandidatos is null || IdentificadorLegivel is null || TipoProcesso is null || UnidadeAdministradora is null
            ? throw new InvalidOperationException("A identidade do processo está incompleta: só o processo conferido pode ser lido como completo.")
            : new IdentidadeDoProcessoConferida(Nome, OrigemCandidatos.Value, IdentificadorLegivel.Value, TipoProcesso, UnidadeAdministradora);

    /// <summary>
    /// Devolve outra identidade com o identificador novo e cópias do tipo e da unidade: a mesma instância aninhada em dois donos
    /// seria recusada pelo mapeamento, e mudar no lugar alteraria a declaração já tirada.
    /// </summary>
    internal IdentidadeDoProcessoDeclarada ComIdentificadorLegivel(IdentificadorLegivel novo) =>
        new(Nome, OrigemCandidatos, novo, TipoProcesso is null ? null : TipoProcesso with { }, UnidadeAdministradora is null ? null : UnidadeAdministradora with { })
        {
            TipoDeAtoDeReferenciaDaAnalise = TipoDeAtoDeReferenciaDaAnalise,
        };

    internal IdentidadeDoProcessoDeclarada Retificada(PlanoDaRetificacao plano) =>
        !plano.MudaOTipoDeAtoDeReferenciaDaAnalise ? this : new(Nome, OrigemCandidatos, IdentificadorLegivel, TipoProcesso is null ? null : TipoProcesso with { }, UnidadeAdministradora is null ? null : UnidadeAdministradora with { })
        {
            TipoDeAtoDeReferenciaDaAnalise = plano.TipoDeAtoDeReferenciaDaAnalise,
        };
}
