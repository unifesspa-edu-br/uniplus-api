namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que a classificação lê das inscrições, fora as notas do ENEM, e os dados calculados que elas ainda não gravaram. São dado
/// pessoal: a representação em texto só diz quantas são.
/// </summary>
internal sealed record EntradasDaClassificacao(
    IReadOnlyList<DadosDaInscricaoNoCalculo> Inscricoes, IReadOnlyList<DadoCalculadoAGravar> CalculadosAGravar)
{
    public override string ToString() => $"{nameof(EntradasDaClassificacao)}: {Inscricoes.Count} inscrições";
}

/// <summary>
/// Lê, das inscrições enviadas do processo, tudo o que a classificação usa além das notas do ENEM. A versão vigente diz quais
/// dados o cálculo cita; o valor de cada um vem da versão do formulário que a inscrição fixou, e as modalidades, do último
/// comprovante, sem avaliar de novo (UNI-REQ-0084, UNI-REQ-0212, ADR-0196). Não grava: o dado calculado que a inscrição ainda
/// não tem volta para quem efetiva o cálculo gravá-lo (ADR-0181).
/// </summary>
/// <remarks>
/// Não autoriza e não trava: quem chama já decidiu a permissão e lê sob a trava do processo e a do cálculo da classificação, que o envio,
/// a correção e o cancelamento da inscrição também pedem, ou no mesmo instante do banco. A lista das participantes é lida uma vez, e as
/// demais leituras seguem essa lista.
/// </remarks>
public sealed class LeituraDasEntradasDaClassificacao(
    ILeitorDasInscricoesParticipantes participantes, ResolucaoDosDadosDasInscricoes resolucao, IComprovanteDaInscricaoRepository comprovantes)
{
    private static readonly HashSet<string> RespostasDiretas = new([DadosCitadosNaVersaoFixada.NascimentoDoCandidato, EdicaoDoEnem.Dado], StringComparer.Ordinal);

    /// <returns>As entradas de todas as inscrições enviadas, ou a recusa da versão que alguma delas fixou e que não se lê.</returns>
    /// <exception cref="InvalidOperationException">
    /// O processo tem homologação das inscrições, e quem participa sai do resultado dela; a versão vigente não tem cálculo; ou uma
    /// inscrição enviada está sem número ou não foi lida.
    /// </exception>
    internal async Task<Result<EntradasDaClassificacao>> LerAsync(Guid processoSeletivoId, ConfiguracaoVigente vigente, CancellationToken cancellationToken)
    {
        ExigirSemHomologacao(vigente);
        IReadOnlySet<string> citados = RegrasDaClassificacaoDoProcesso.Da(vigente.Configuracao.Avaliacao, vigente.Configuracao.Vagas).DadosCitados();
        IReadOnlyList<InscricaoParticipante> inscricoes = await participantes.LerAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);
        PedidoDeDadosDasInscricoes pedido = new(processoSeletivoId, vigente.NumeroDaVersao, citados, [.. inscricoes.Select(NaVersaoFixada)]) { RespostasDiretas = RespostasDiretas };
        Result<Dictionary<Guid, Result<DadosResolvidosDaInscricao>>> resolvidos = await resolucao.ResolverAsync(pedido, cancellationToken).ConfigureAwait(false);
        if (resolvidos.IsFailure) return Result<EntradasDaClassificacao>.Failure(resolvidos.Error!);
        // Sem os dados de uma pessoa a ordem do curso seria falsa: a versão que não se lê recusa a leitura inteira.
        if (inscricoes.Select(inscricao => resolvidos.Value![inscricao.Id]).FirstOrDefault(static dados => dados.IsFailure) is { } recusada)
            return Result<EntradasDaClassificacao>.Failure(recusada.Error!);
        Dictionary<Guid, CodigosDeModalidadeDaInscricao> modalidades = await ModalidadesAsync(inscricoes, cancellationToken).ConfigureAwait(false);
        return Result<EntradasDaClassificacao>.Success(new(
            [.. inscricoes.Select(inscricao => Montar(inscricao, resolvidos.Value![inscricao.Id].Value!, modalidades.GetValueOrDefault(inscricao.Id)))],
            [.. inscricoes.SelectMany(inscricao => resolvidos.Value![inscricao.Id].Value!.CalculadosAGravar)]));
    }

    private static void ExigirSemHomologacao(ConfiguracaoVigente vigente)
    {
        if (vigente.Configuracao.Cronograma.CronogramaFases.Any(static fase => fase.RegraDeHomologacao is not null))
            throw new InvalidOperationException("O processo tem homologação das inscrições: quem participa da classificação sai do resultado dela, e não de todas as inscrições enviadas.");
    }

    private static InscricaoNaVersaoFixada NaVersaoFixada(InscricaoParticipante inscricao) =>
        new(inscricao.Id, inscricao.VersaoFormularioId, inscricao.Opcoes.Primeira, inscricao.Opcoes.Segunda, inscricao.PrimeiroEnvioEm);

    private async Task<Dictionary<Guid, CodigosDeModalidadeDaInscricao>> ModalidadesAsync(
        IReadOnlyList<InscricaoParticipante> inscricoes, CancellationToken cancellationToken)
    {
        Dictionary<Guid, CodigosDeModalidadeDaInscricao> modalidades = [];
        foreach (InscricaoParticipante[] parte in inscricoes.Chunk(ResolucaoDosDadosDasInscricoes.InscricoesPorLeitura))
        {
            foreach ((Guid id, CodigosDeModalidadeDaInscricao codigos) in await comprovantes
                .ObterModalidadesDoComprovanteMaisRecenteAsync([.. parte.Select(static inscricao => inscricao.Id)], cancellationToken).ConfigureAwait(false))
                modalidades[id] = codigos;
        }
        return modalidades;
    }

    private static DadosDaInscricaoNoCalculo Montar(InscricaoParticipante inscricao, DadosResolvidosDaInscricao resolvidos, CodigosDeModalidadeDaInscricao? modalidades) => new(
        inscricao.Id,
        inscricao.NumeroInscricao ?? throw new InvalidOperationException($"A inscrição enviada {inscricao.Id} está sem número."),
        inscricao.Opcoes,
        ModalidadesPorOferta(inscricao.Opcoes, modalidades),
        [.. Edicoes(resolvidos.RespostasDiretas)],
        resolvidos.RespostasDiretas.TryGetValue(DadosCitadosNaVersaoFixada.NascimentoDoCandidato, out JsonElement nascimento) ? DiaDoCalendario.Ler(nascimento) : null,
        resolvidos.Dados);

    // A oferta escolhida entra mesmo sem modalidade: a falta aparece na conferência, em vez de sumir.
    private static Dictionary<Guid, IReadOnlySet<string>> ModalidadesPorOferta(OpcoesDeCursoDaInscricao opcoes, CodigosDeModalidadeDaInscricao? modalidades)
    {
        Dictionary<Guid, IReadOnlySet<string>> porOferta = [];
        if (opcoes.Primeira is { } primeira) porOferta[primeira] = Conjunto(modalidades?.Primeira);
        if (opcoes.Segunda is { } segunda) porOferta[segunda] = Conjunto(modalidades?.Segunda);
        return porOferta;
    }

    private static HashSet<string> Conjunto(IReadOnlyList<string>? codigos) => new(codigos ?? [], StringComparer.Ordinal);

    private static IEnumerable<EdicaoDoEnemDaNota> Edicoes(IReadOnlyDictionary<string, JsonElement> respostas) =>
        respostas.TryGetValue(EdicaoDoEnem.Dado, out JsonElement escolhidas)
            ? (RespostaDeCampo.Codigos(escolhidas) ?? throw new InvalidOperationException("A edição do ENEM gravada na inscrição não é um código nem uma lista de códigos."))
                .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Select(EdicaoDoEnemDaNota.De)
            : [];
}
