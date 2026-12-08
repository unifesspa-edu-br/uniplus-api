namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Referencias;

/// <summary>
/// A publicação e a retificação só congelam proteção que o Representante do controlador aprovou (ADR-0153): o tipo de
/// documento de cada exigência e o dado do candidato que o processo usa — coletado, citado por regra, gatilho ou
/// formulário, derivado por ele ou comprovado por uma exigência — precisam estar aprovados no catálogo de hoje. O item
/// que voltou a pendente depois de vinculado também barra, inclusive na retificação, e se resolve pela aprovação ou pelo
/// aceite da recomendação. O tipo exigido que o cadastro não devolve mais (excluído) não passa como aprovado. Cada item
/// é recusado sem campo, juntos, com o alvo em <c>Origem</c>, e a mensagem o nomeia como o catálogo o nomeia.
/// </summary>
/// <remarks>
/// O dado derivado que nenhum item do processo usa continua no envelope, congelado como a versão vigente o tem, mas não
/// bloqueia: o que barra é a proteção que o processo de dado depende.
/// </remarks>
internal static class ConferenciaDaAprovacaoDaProtecao
{
    private const string OrientacaoDaAprovacao =
        "Peça ao administrador do catálogo que envie a solicitação de aprovação ou, se houver ajuste recomendado, que aceite a recomendação; ";

    /// <summary>
    /// Junta as pendências dos tipos de documento e as dos dados. A aprovação é do cadastro, e não do documento da
    /// configuração, então as causas chegam sem campo e a mensagem diz o tipo ou o dado que aguarda a aprovação.
    /// </summary>
    public static Result Conferir(
        ProcessoSeletivo processo,
        IReadOnlyDictionary<Guid, TipoDocumentoView> tiposVivos,
        IReadOnlyList<DadoCandidatoView> catalogoDeDados)
    {
        ArgumentNullException.ThrowIfNull(processo);
        ArgumentNullException.ThrowIfNull(tiposVivos);
        ArgumentNullException.ThrowIfNull(catalogoDeDados);

        List<FieldError> erros =
        [
            .. PendenciasDosTiposDeDocumento(processo, tiposVivos),
            .. PendenciasDosDados(processo, catalogoDeDados),
        ];

        return erros.Count > 0 ? Result.ValidationFailure(erros) : Result.Success();
    }

    /// <summary>Os tipos de documento exigidos que o cadastro não devolve mais ou que aguardam a aprovação; o tipo vai em <c>Origem</c>.</summary>
    public static IEnumerable<FieldError> PendenciasDosTiposDeDocumento(
        ProcessoSeletivo processo, IReadOnlyDictionary<Guid, TipoDocumentoView> tiposVivos)
    {
        List<Guid> exigidos = [.. processo.DocumentosExigidos.Select(static d => d.TipoDocumentoOrigemId).Distinct()];
        IEnumerable<FieldError> naoEncontrados = exigidos.Where(id => !tiposVivos.ContainsKey(id)).Select(TipoExigidoNaoEncontrado);
        IEnumerable<FieldError> pendentes = exigidos.Where(tiposVivos.ContainsKey).Select(id => tiposVivos[id])
            .Where(static tipo => !tipo.Protecao.Aprovada)
            .OrderBy(static tipo => tipo.Codigo, StringComparer.Ordinal)
            .Select(TipoExigidoPendente);
        return [.. naoEncontrados, .. pendentes];
    }

    /// <summary>Os dados do candidato que o processo usa e que aguardam a aprovação; o código do dado vai em <c>Origem</c>.</summary>
    public static IEnumerable<FieldError> PendenciasDosDados(
        ProcessoSeletivo processo, IReadOnlyList<DadoCandidatoView> catalogoDeDados)
    {
        HashSet<string> usados = new(ReferenciasVivas.Vinculos(processo.Declaracao()).Dados, StringComparer.Ordinal);
        usados.UnionWith(processo.DocumentosExigidos.SelectMany(static d => d.DadosComprovados));

        return catalogoDeDados
            .Where(f => !f.ProtecaoAprovada && usados.Contains(f.Codigo))
            .OrderBy(static f => f.Codigo, StringComparer.Ordinal)
            .Select(DadoUsadoPendente);
    }

    private static FieldError TipoExigidoNaoEncontrado(Guid tipoId) =>
        new(null, new DomainError(
            ProcessoSeletivoErrorCodes.TipoDocumentoDoVinculoNaoEncontrado,
            "O tipo de documento exigido pelo processo não existe mais no cadastro; troque a exigência."), Origem: tipoId.ToString());

    private static FieldError TipoExigidoPendente(TipoDocumentoView tipo) =>
        new(null, new DomainError(
            ProcessoSeletivoErrorCodes.TipoDocumentoComProtecaoPendente,
            $"O tipo de documento '{tipo.Nome}', exigido pelo processo, aguarda a aprovação do Representante do controlador, "
            + $"e o processo só pode ser publicado ou retificado depois dela. {OrientacaoDaAprovacao}ou troque o tipo de documento da exigência."), Origem: tipo.Codigo);

    private static FieldError DadoUsadoPendente(DadoCandidatoView dado) =>
        new(null, new DomainError(
            ProcessoSeletivoErrorCodes.DadoComProtecaoPendente,
            $"O dado do candidato '{dado.Nome}', usado pelo processo, aguarda a aprovação do Representante do controlador, "
            + $"e o processo só pode ser publicado ou retificado depois dela. {OrientacaoDaAprovacao}"
            + "ou retire o dado do formulário, da regra, da condição ou da exigência de documento que o usa."), Origem: dado.Codigo);
}
