namespace Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Queries.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Relaciona as pessoas convocadas nas chamadas da fase quanto a uma análise, com a situação de cada uma. A linha é a convocação: a
/// mesma inscrição aparece uma vez em cada chamada. A situação de todas se apura antes de separar em páginas, e o acesso a cada
/// inscrição mostrada é registrado antes da resposta. O nome é gravado cifrado: a busca por nome, como o filtro de deficiência, lê o
/// de todos os que atendem aos demais filtros, e o pedido fica registrado antes disso.
/// </summary>
public sealed class ConsultaDasConvocacoesDaAnalise(LeituraDaAnaliseNasChamadas nasChamadas, ApuracaoDasConvocacoesDaAnalise apuracao,
    DadosDasPessoasNaAnalise dados, IPaginadorEmMemoria paginador, AcessoAsInscricoesExibidas exibidas, IVerificadorDeAcesso verificador)
{
    internal async Task<Result<PaginaDeConvocacoesDaAnalise>> ListarAsync(
        ListarConvocacoesDaAnaliseQuery query, CancellationToken cancellationToken)
    {
        PedidoDasConvocacoesDaAnalise pedido = PedidoDasConvocacoesDaAnalise.De(query.Filtros);
        Result<IReadOnlyList<AnaliseNaChamada>> chamadas = await ChamadasAsync(
            query.Fase, query.Filtros.AnaliseId, pedido, cancellationToken).ConfigureAwait(false);
        if (chamadas.IsFailure) return Result<PaginaDeConvocacoesDaAnalise>.ValidationFailure(chamadas.Errors);
        Result<IReadOnlyList<ConvocacaoNaAnalise>> linhas = await LinhasDoPedidoAsync(
            query, pedido, chamadas.Value!, cancellationToken).ConfigureAwait(false);
        if (linhas.IsFailure) return Result<PaginaDeConvocacoesDaAnalise>.Failure(linhas.Error!);
        return await EntregarAsync(query, paginador.Paginar(linhas.Value!, query.Pagina, Forma(query, pedido)),
            ResumoDosConvocadosDaAnalise.EhBiopsicossocial(chamadas.Value!), cancellationToken).ConfigureAwait(false);
    }

    // A deficiência se confere antes do nome: a busca decifra o de menos pessoas.
    private async Task<Result<IReadOnlyList<ConvocacaoNaAnalise>>> LinhasDoPedidoAsync(ListarConvocacoesDaAnaliseQuery query,
        PedidoDasConvocacoesDaAnalise pedido, IReadOnlyList<AnaliseNaChamada> chamadas, CancellationToken cancellationToken)
    {
        IReadOnlyList<ConvocacaoNaAnalise> linhas = await apuracao
            .ApurarAsync(chamadas, pedido.Filtro, cancellationToken).ConfigureAwait(false);
        if (pedido.LeDadoDeTodos)
        {
            Result registro = await AcessoAIndicacaoDeBanca.RegistrarPedidoAsync(
                exibidas, verificador, query.Fase, query.Filtros.AnaliseId!.Value, cancellationToken).ConfigureAwait(false);
            if (registro.IsFailure) return Result<IReadOnlyList<ConvocacaoNaAnalise>>.Failure(registro.Error!);
        }

        linhas = await ComADeficienciaAsync(linhas, pedido.TipoDeDeficiencia, cancellationToken).ConfigureAwait(false);
        return Result<IReadOnlyList<ConvocacaoNaAnalise>>.Success(await QueCasamComABuscaAsync(
            query.Fase.ProcessoSeletivoId, linhas, pedido.Busca, cancellationToken).ConfigureAwait(false));
    }

    private async Task<IReadOnlyList<ConvocacaoNaAnalise>> ComADeficienciaAsync(
        IReadOnlyList<ConvocacaoNaAnalise> linhas, string? tipo, CancellationToken cancellationToken)
    {
        if (tipo is null) return linhas;
        IReadOnlyDictionary<Guid, IReadOnlyList<TipoDeDeficienciaNaAnaliseDto>> deficiencias = await dados
            .DeficienciasAsync([.. linhas.Select(static linha => linha.NaVersao)], cancellationToken).ConfigureAwait(false);
        return [.. linhas.Where(linha => deficiencias[linha.IdDaLinha]
            .Any(informada => string.Equals(informada.Codigo, tipo, StringComparison.Ordinal)))];
    }

    // Com algarismo no texto, procura no número da inscrição e não lê nome.
    private async Task<IReadOnlyList<ConvocacaoNaAnalise>> QueCasamComABuscaAsync(Guid processoId,
        IReadOnlyList<ConvocacaoNaAnalise> linhas, TermoDaBuscaNosCadastros? termo, CancellationToken cancellationToken)
    {
        if (termo is null) return linhas;
        Guid[] inscricoes = Inscricoes(linhas);
        if (termo.TrechoDoNumero is { } trecho)
        {
            IReadOnlyDictionary<Guid, string> numeros = await dados.NumerosAsync(processoId, inscricoes, cancellationToken).ConfigureAwait(false);
            return Casando(linhas, numeros, numero => FormaParaComparacao.De(numero).Contains(trecho, StringComparison.Ordinal));
        }

        IReadOnlyDictionary<Guid, string> nomes = await dados.NomesAsync(processoId, inscricoes, cancellationToken).ConfigureAwait(false);
        return Casando(linhas, nomes, termo.ApareceNoNome);
    }

    private static ConvocacaoNaAnalise[] Casando(
        IReadOnlyList<ConvocacaoNaAnalise> linhas, IReadOnlyDictionary<Guid, string> daInscricao, Func<string, bool> casa) =>
        [.. linhas.Where(linha => daInscricao.TryGetValue(linha.Convocado.Convocacao.InscricaoId, out string? texto) && casa(texto))];

    /// <summary>Lê as mesmas situações da relação, sem ler quem é cada pessoa e sem registro por inscrição.</summary>
    internal async Task<Result<ResumoDasConvocacoesDaAnaliseDto>> ResumirAsync(
        ObterResumoDasConvocacoesDaAnaliseQuery query, CancellationToken cancellationToken)
    {
        PedidoDasConvocacoesDaAnalise pedido = PedidoDasConvocacoesDaAnalise.De(query.Filtros);
        Result<IReadOnlyList<AnaliseNaChamada>> chamadas = await ChamadasAsync(
            query.Fase, query.Filtros.AnaliseId, pedido, cancellationToken).ConfigureAwait(false);
        if (chamadas.IsFailure) return Result<ResumoDasConvocacoesDaAnaliseDto>.ValidationFailure(chamadas.Errors);
        IReadOnlyList<ConvocacaoNaAnalise> linhas = await apuracao
            .ApurarAsync(chamadas.Value!, pedido.Filtro, cancellationToken).ConfigureAwait(false);
        return Result<ResumoDasConvocacoesDaAnaliseDto>.Success(ResumoDosConvocadosDaAnalise.De(chamadas.Value!, linhas));
    }

    // As recusas do pedido e a da análise saem juntas.
    private async Task<Result<IReadOnlyList<AnaliseNaChamada>>> ChamadasAsync(
        FaseNaIndicacao fase, Guid? analiseId, PedidoDasConvocacoesDaAnalise pedido, CancellationToken cancellationToken)
    {
        if (analiseId is not { } analise || !LeituraDasAnalisesDaChamada.Alcanca(fase, analise))
            return Recusadas([.. pedido.Recusas, PedidoDasConvocacoesDaAnalise.RecusaDaAnalise(analiseId)]);
        Result<IReadOnlyList<AnaliseNaChamada>> chamadas = await nasChamadas
            .LerAsync(fase, analise, cancellationToken).ConfigureAwait(false);
        if (chamadas.IsFailure) return chamadas;
        FieldError[] recusas = [.. pedido.Recusas, .. pedido.RecusasNas(chamadas.Value!)];
        return recusas.Length == 0 ? chamadas : Recusadas(recusas);
    }

    private static Result<IReadOnlyList<AnaliseNaChamada>> Recusadas(IReadOnlyList<FieldError> recusas) =>
        Result<IReadOnlyList<AnaliseNaChamada>>.ValidationFailure(recusas);

    // A continuação de uma página só vale para o mesmo processo, fase, análise e filtros.
    private static string?[] Forma(ListarConvocacoesDaAnaliseQuery query, PedidoDasConvocacoesDaAnalise pedido) =>
    [
        query.Fase.ProcessoSeletivoId.ToString("D"), query.Fase.FaseId.ToString("D"), query.Filtros.AnaliseId!.Value.ToString("D"),
        .. pedido.Filtro.Forma(), pedido.TipoDeDeficiencia, FormaParaComparacao.Termo(query.Filtros.Busca),
    ];

    // O registro de cada inscrição mostrada vem antes de ler quem é a pessoa.
    private async Task<Result<PaginaDeConvocacoesDaAnalise>> EntregarAsync(ListarConvocacoesDaAnaliseQuery query,
        PaginaEmMemoria<ConvocacaoNaAnalise> pagina, bool biopsicossocial, CancellationToken cancellationToken)
    {
        Result registro = await AcessoAIndicacaoDeBanca.RegistrarExibidasAsync(
            exibidas, query.Fase, query.Filtros.AnaliseId!.Value, Inscricoes(pagina.Itens), cancellationToken).ConfigureAwait(false);
        if (registro.IsFailure) return Result<PaginaDeConvocacoesDaAnalise>.Failure(registro.Error!);
        IReadOnlyList<ConvocacaoDaAnaliseDto> itens = await LinhasAsync(
            query.Fase.ProcessoSeletivoId, pagina.Itens, biopsicossocial, cancellationToken).ConfigureAwait(false);
        return Result<PaginaDeConvocacoesDaAnalise>.Success(
            new(itens, pagina.Anterior, pagina.Proximo, query.IncluirTotal ? pagina.Total : null));
    }

    private static Guid[] Inscricoes(IReadOnlyList<ConvocacaoNaAnalise> linhas) =>
        [.. linhas.Select(static linha => linha.Convocado.Convocacao.InscricaoId).Distinct()];

    private async Task<IReadOnlyList<ConvocacaoDaAnaliseDto>> LinhasAsync(Guid processoId,
        IReadOnlyList<ConvocacaoNaAnalise> daPagina, bool biopsicossocial, CancellationToken cancellationToken)
    {
        Guid[] inscricoes = Inscricoes(daPagina);
        IReadOnlyDictionary<Guid, string> numeros = await dados.NumerosAsync(processoId, inscricoes, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, string> nomes = await dados.NomesAsync(processoId, inscricoes, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, IReadOnlyList<TipoDeDeficienciaNaAnaliseDto>>? deficiencias = !biopsicossocial ? null
            : await dados.DeficienciasAsync([.. daPagina.Select(static linha => linha.NaVersao)], cancellationToken).ConfigureAwait(false);
        return [.. daPagina.Select(linha => Linha(linha, numeros[linha.Convocado.Convocacao.InscricaoId],
            nomes.GetValueOrDefault(linha.Convocado.Convocacao.InscricaoId), deficiencias?[linha.IdDaLinha]))];
    }

    private static ConvocacaoDaAnaliseDto Linha(ConvocacaoNaAnalise linha, string numeroDaInscricao, string? nome,
        IReadOnlyList<TipoDeDeficienciaNaAnaliseDto>? deficiencias) => new()
        {
            ConvocacaoId = linha.IdDaLinha,
            NumeroInscricao = numeroDaInscricao,
            Nome = nome,
            Modalidade = new(linha.Convocado.Modalidade, linha.Convocado.Convocacao.GrupoDeVagasDeOrigem.ModalidadeNome),
            Curso = linha.Convocado.Oferta.CursoNome,
            CidadeDoLocalDeOferta = linha.Convocado.Oferta.CidadeDoLocalDeOferta,
            Chamada = new(linha.Convocado.DaChamada.Chamada.ChamadaId, linha.Convocado.DaChamada.Chamada.Numero),
            Situacao = CodigoComRotulo<SituacaoNaAnalise>.De(linha.Situacao),
            Banca = linha.Banca(),
            Deficiencias = deficiencias,
        };
}
