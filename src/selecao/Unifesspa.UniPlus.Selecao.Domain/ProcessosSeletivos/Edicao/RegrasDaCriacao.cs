namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Prazos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os campos sem os quais um processo não nasce.</summary>
internal static class RegrasDaCriacao
{
    internal static IReadOnlyList<FieldError> Recusas(ConfiguracaoDeclarada configuracao) =>
    [
        .. CompletudeDaIdentificacao.Recusas(configuracao),
        .. CausasDaRecusa.Da(ContagemDePrazos.PendenciaDoIdentificadorLegivel(configuracao), IdentidadeDoProcessoDeclarada.CampoDoIdentificadorLegivel),
        .. CausasDaRecusa.Da(ContagemDePrazos.PendenciaDaLocalidade(configuracao), IdentidadeDoProcessoDeclarada.CampoDaLocalidade),
    ];

    internal static void Conferir(
        string nome,
        TipoProcessoSnapshot tipoProcesso,
        OrigemCandidatos origemCandidatos,
        Guid unidadeAdministradoraOrigemId,
        UnidadeAdministradoraSnapshot unidadeAdministradora,
        LocalidadeRegente localidade,
        IdentificadorLegivel identificadorLegivel)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nome);
        ConferirNome(nome);
        ConferirTipoEOrigem(tipoProcesso, origemCandidatos);
        ConferirUnidade(unidadeAdministradoraOrigemId, unidadeAdministradora);
        ArgumentNullException.ThrowIfNull(localidade);
        ArgumentException.ThrowIfNullOrWhiteSpace(identificadorLegivel.Valor, nameof(identificadorLegivel));
    }

    private static void ConferirTipoEOrigem(TipoProcessoSnapshot tipoProcesso, OrigemCandidatos origemCandidatos)
    {
        if (tipoProcesso is null)
        {
            throw new ArgumentException("Tipo do processo é obrigatório.", nameof(tipoProcesso));
        }

        if (!Enum.IsDefined(origemCandidatos))
        {
            throw new ArgumentException("Origem dos candidatos é obrigatória.", nameof(origemCandidatos));
        }
    }

    private static void ConferirUnidade(Guid unidadeAdministradoraOrigemId, UnidadeAdministradoraSnapshot unidadeAdministradora)
    {
        if (unidadeAdministradoraOrigemId == Guid.Empty)
        {
            throw new ArgumentException("Unidade administradora é obrigatória.", nameof(unidadeAdministradoraOrigemId));
        }

        ArgumentNullException.ThrowIfNull(unidadeAdministradora);
    }

    private static void ConferirNome(string nome)
    {
        if (!DocumentoDoRascunho.NomeCabe(nome))
        {
            throw new ArgumentException(DocumentoDoRascunho.MensagemDeNomeAcimaDoLimite, nameof(nome));
        }
    }
}
