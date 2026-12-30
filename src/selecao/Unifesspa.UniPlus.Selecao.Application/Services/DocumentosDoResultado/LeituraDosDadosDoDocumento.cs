namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services.MotivoDaEliminacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Lê o cálculo, os pareceres que valem para ele e os nomes gravados, e calcula o resumo deles. A configuração é sempre a da versão que o
/// cálculo usou, mesmo que outra já esteja em vigor.
/// </summary>
/// <remarks>Não autoriza, não trava e não abre transação: quem chama decide a permissão antes. Não decifra nada.</remarks>
public sealed class LeituraDosDadosDoDocumento(
    ILeitorDoCalculoInteiro calculos, ConfiguracaoVigenteDoProcesso configuracoes, IPareceresDaClassificacaoRepository pareceres,
    TextoDoMotivo motivos, IInscricaoRepository inscricoes, INomesDasInscricoes nomes, MotivosDoPreliminar anteriores)
{
    /// <exception cref="InvalidOperationException">O cálculo não existe ou é de outro item do edital.</exception>
    internal async Task<CalculoDaClassificacao> LerCalculoAsync(
        OcorrenciaDoItemDoEdital item, Guid calculoId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(item);
        CalculoDaClassificacao? calculo = await calculos.LerAsync(item.ProcessoSeletivoId, calculoId, cancellationToken).ConfigureAwait(false);
        return calculo is not null && calculo.ItemDoEdital == item.ItemDoEdital && calculo.CicloDoItem == item.CicloDoItem
            ? calculo
            : throw new InvalidOperationException($"O cálculo {calculoId} não foi encontrado no item do edital informado.");
    }

    /// <param name="calculo">O que <see cref="LerCalculoAsync"/> devolveu para o item.</param>
    /// <returns>Os dados do documento, ou a falha da leitura da versão publicada que o cálculo usou.</returns>
    /// <exception cref="InvalidOperationException">A versão do cálculo não tem um dado que toda versão publicada com resultado tem.</exception>
    internal async Task<Result<DadosLidosDoDocumento>> LerAsync(
        OcorrenciaDoItemDoEdital item, CalculoDaClassificacao calculo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(calculo);
        Result<ConfiguracaoVigente> versao = await configuracoes
            .LerDaVersaoAsync(item.ProcessoSeletivoId, calculo.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        return versao.IsFailure
            ? Result<DadosLidosDoDocumento>.Failure(versao.Error!)
            : await NaVersaoAsync(item, calculo, versao.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<DadosLidosDoDocumento>> NaVersaoAsync(
        OcorrenciaDoItemDoEdital item, CalculoDaClassificacao calculo, ConfiguracaoVigente versao, CancellationToken cancellationToken)
    {
        FormaDoNomePublico formaDoNome = FormaDoNome(versao.Configuracao);
        Guid[] ids = [.. calculo.Inscricoes.Select(static inscricao => inscricao.InscricaoId)];
        IReadOnlyDictionary<Guid, ParecerVigenteDaClassificacao> vigentes = await pareceres
            .ObterVigentesAsync(item, ids, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, ParecerDaClassificacao> validos = PareceresQueValem.Para(calculo, vigentes.Values);
        Result<MotivosDoDocumento> eliminadas = await MotivosAsync(item, calculo, versao, validos.Values, cancellationToken).ConfigureAwait(false);
        if (eliminadas.IsFailure) { return Result<DadosLidosDoDocumento>.Failure(eliminadas.Error!); }
        InscricaoNoDocumento[] lidas = await InscricoesAsync(item.ProcessoSeletivoId, ids, eliminadas.Value!.Motivos, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<NomeGravado> gravados = formaDoNome is SemNome ? [] : await nomes.LerGravadosAsync(ids, cancellationToken).ConfigureAwait(false);
        return Result<DadosLidosDoDocumento>.Success(new(
            new(calculo, versao.Configuracao.Vagas, versao.Configuracao.Avaliacao, formaDoNome, lidas),
            ResumoDoDocumento.SemAssinantes(calculo, [.. validos.Values.Select(static parecer => parecer.Id)], formaDoNome, gravados, eliminadas.Value!.Origem),
            gravados, Resultado(versao, calculo.ItemDoEdital), CasasDaNota(versao.Configuracao)));
    }

    internal static FormaDoNomePublico FormaDoNome(ConfiguracaoPublicada configuracao) =>
        FormaDoNomePublico.De(configuracao.DivulgacaoETaxa.ConfiguracaoDivulgacao, configuracao.RegraDoNomeAbreviado);

    // Só o parecer de quem foi eliminado em todos os cursos leva o motivo e os itens do edital ao documento.
    private async Task<Result<MotivosDoDocumento>> MotivosAsync(
        OcorrenciaDoItemDoEdital item, CalculoDaClassificacao calculo, ConfiguracaoVigente versao,
        IEnumerable<ParecerDaClassificacao> validos, CancellationToken cancellationToken)
    {
        ParecerDaClassificacao[] desfavoraveis = [.. validos.Where(static parecer => parecer.Sentido == SentidoDoMotivo.Desfavoravel)];
        Dictionary<Guid, EliminacaoPorParecer> proprios = new(await motivos.LerAsync(item, versao.NumeroDaVersao, desfavoraveis, cancellationToken).ConfigureAwait(false));
        if (Resultado(versao, item.ItemDoEdital).Papel != PapelDaPublicacaoPrevista.Definitivo) { return Result<MotivosDoDocumento>.Success(new(proprios, null)); }
        Guid[] pendentes = [.. calculo.Inscricoes.Where(inscricao => inscricao.Sentido == SentidoDoMotivo.Desfavoravel && !proprios.ContainsKey(inscricao.InscricaoId))
            .Select(static inscricao => inscricao.InscricaoId)];
        if (pendentes.Length == 0) { return Result<MotivosDoDocumento>.Success(new(proprios, null)); }
        Result<MotivosRepetidos> repetidos = await anteriores.LerAsync(item, calculo, versao, pendentes, cancellationToken).ConfigureAwait(false);
        if (repetidos.IsFailure) { return Result<MotivosDoDocumento>.Failure(repetidos.Error!); }
        List<Guid> usados = [];
        foreach ((Guid id, MotivoRepetido motivo) in repetidos.Value!.Inscricoes)
        {
            proprios.Add(id, motivo.EliminacaoPorParecer);
            usados.Add(motivo.ParecerId);
        }
        OrigemDosMotivosDoPreliminar? origem = usados.Count == 0 ? null : new(repetidos.Value.VersaoConfiguracaoId!.Value, usados);
        return Result<MotivosDoDocumento>.Success(new(proprios, origem));
    }

    private sealed record MotivosDoDocumento(Dictionary<Guid, EliminacaoPorParecer> Motivos, OrigemDosMotivosDoPreliminar? Origem);

    private async Task<InscricaoNoDocumento[]> InscricoesAsync(
        Guid processoId, Guid[] ids, IReadOnlyDictionary<Guid, EliminacaoPorParecer> eliminadas, CancellationToken cancellationToken)
    {
        IReadOnlyList<ResumoDaInscricaoDoProcesso> lidas = await inscricoes
            .ObterResumosAsync(processoId, ids, new(Nome: false, Cpf: false), cancellationToken).ConfigureAwait(false);
        return [.. lidas.Select(lida => new InscricaoNoDocumento(
            lida.Id, lida.NumeroInscricao ?? throw new InvalidOperationException("Uma inscrição do cálculo não tem número."),
            NomeDeExibicao: null, eliminadas.GetValueOrDefault(lida.Id)))];
    }

    internal static ResultadoNoDocumento Resultado(ConfiguracaoVigente versao, string itemDoEdital)
    {
        ProjecaoDosProdutosPrevistos.Declarado declarado = ProjecaoDosProdutosPrevistos.Declarados(versao.Configuracao)
            .FirstOrDefault(produto => produto.Item.Chave == itemDoEdital) ?? throw Falta("o item do edital do cálculo");
        IdentidadeDoItemDoEdital item = declarado.Item;
        return new(
            versao.Configuracao.Nome ?? throw Falta("o nome do processo"),
            versao.Configuracao.IdentificadorLegivel ?? throw Falta("o identificador do processo"),
            versao.TiposDeAto.GetValueOrDefault(item.AtoCodigo)?.Nome ?? throw Falta("o nome do item do edital"),
            item.Papel ?? throw Falta("se o resultado é preliminar ou definitivo"),
            versao.Configuracao.Cronograma.Localidade ?? throw Falta("o município do processo"));
    }

    internal static int CasasDaNota(ConfiguracaoPublicada configuracao) =>
        PrecisaoDaNotaDoEdital.Da(configuracao.Avaliacao.Classificacao)?.Casas ?? throw Falta("as casas decimais da nota final");

    private static InvalidOperationException Falta(string dado) => new($"A versão publicada que o cálculo usou não informa {dado}.");
}
