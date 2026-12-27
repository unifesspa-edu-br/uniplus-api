namespace Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>As avaliações encontradas, na ordem do pedido, e as recusas delas, por motivo e depois por posição.</summary>
internal sealed record CadastrosConferidos(IReadOnlyList<AvaliacaoDaConvocacao> Avaliacoes, IReadOnlyList<FieldError> Recusas);

/// <summary>
/// Confere os cadastros do pedido, lidos depois dos bloqueios. O papel da banca e o limite são os da versão que a chamada de cada um segue.
/// O cadastro não encontrado só deixa fora das demais conferências a si próprio; sem designação de destino, não se confere o que depende
/// dela. O cadastro que já tem parecer, ou a pré-análise concluída, é recusado com ou sem destino.
/// </summary>
public sealed class ConferenciaDosCadastros(ConfiguracaoVigenteDoProcesso configuracoes, IAvaliacoesDaConvocacaoRepository avaliacoes,
    InicioDaAnaliseDaConvocacao inicioDaAnalise)
{
    private sealed record Encontrado(IdentificadorDoPedido Pedido, CadastroNaBanca Lido, DistribuicaoDosCadastrosDaBanca Distribuicao)
    {
        internal AvaliacaoDaConvocacao Avaliacao => Lido.Avaliacao;
    }

    internal async Task<CadastrosConferidos> ConferirAsync(AtribuirCadastrosCommand command, AtribuicaoPreparada preparada,
        DesignacaoNaBanca? destino, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        List<Encontrado> encontrados = await EncontrarAsync(command, preparada.Pedido, cancellationToken).ConfigureAwait(false);
        List<FieldError> recusas =
        [
            .. preparada.Pedido.Cadastros.Except(encontrados.Select(static cadastro => cadastro.Pedido))
                .Select(static cadastro => cadastro.Recusado(AvaliacaoDaConvocacaoErrors.NaoEncontrada())),
            .. encontrados.Where(cadastro => preparada.AtribuicoesAntesDaEspera.GetValueOrDefault(cadastro.Avaliacao.Id) != cadastro.Avaliacao.AtribuicaoVigenteId)
                .Select(static cadastro => cadastro.Pedido.Recusado(AvaliacaoDaConvocacaoErrors.AtribuicaoMudou())),
        ];
        recusas.AddRange(await RecusasPeloInicioDaAnaliseAsync(command.ProcessoSeletivoId, encontrados, instante, cancellationToken).ConfigureAwait(false));
        recusas.AddRange(destino is null
            ? RecusasPorEstaremConcluidos(encontrados)
            : await RecusasPeloDestinoAsync(encontrados, destino, cancellationToken).ConfigureAwait(false));

        return new([.. encontrados.Select(static cadastro => cadastro.Avaliacao)], recusas);
    }

    private async Task<List<Encontrado>> EncontrarAsync(AtribuirCadastrosCommand command, PedidoDeAtribuicao pedido, CancellationToken cancellationToken)
    {
        IReadOnlyList<CadastroNaBanca> lidos = await avaliacoes
            .ListarNaBancaAsync(pedido.AvaliacaoIds, command.AtoAutorizado.Vinculos.BancaId, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, DistribuicaoDosCadastrosDaBanca> distribuicoes = await DistribuicoesPorVersaoAsync(
            command, lidos.Select(static cadastro => cadastro.VersaoConfiguracaoId).Distinct(), cancellationToken).ConfigureAwait(false);
        return
        [
            .. from item in pedido.Cadastros
               join cadastro in lidos on item.Id equals cadastro.Avaliacao.Id
               where distribuicoes.ContainsKey(cadastro.VersaoConfiguracaoId)
               select new Encontrado(item, cadastro, distribuicoes[cadastro.VersaoConfiguracaoId]),
        ];
    }

    private async Task<Dictionary<Guid, DistribuicaoDosCadastrosDaBanca>> DistribuicoesPorVersaoAsync(AtribuirCadastrosCommand command,
        IEnumerable<Guid> versoes, CancellationToken cancellationToken)
    {
        Dictionary<Guid, DistribuicaoDosCadastrosDaBanca> distribuicoes = [];
        foreach (Guid versao in versoes)
        {
            BancaDaEtapa? banca = await ConfiguracaoDaBancaDoAto.BancaDaChamadaAsync(configuracoes, command.AtoAutorizado,
                command.ProcessoSeletivoId, versao, BancaQueAnalisaCadastros.QueDistribui, cancellationToken).ConfigureAwait(false);
            if (banca is not null) distribuicoes.Add(versao, banca.Distribuicao);
        }

        return distribuicoes;
    }

    // Sem saber o prazo de uma das chamadas, nenhum cadastro é atribuído: a falha da leitura sai uma vez, sem posição.
    private async Task<IEnumerable<FieldError>> RecusasPeloInicioDaAnaliseAsync(Guid processoId, List<Encontrado> encontrados,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<IReadOnlyDictionary<Guid, InicioDaAnalise>> inicios = await inicioDaAnalise.LerDasChamadasAsync(
            processoId, [.. encontrados.Select(static cadastro => cadastro.Lido.ChamadaId)], instante, cancellationToken).ConfigureAwait(false);
        return inicios.IsFailure
            ? [new(null, inicios.Error!)]
            : from cadastro in encontrados
              let recusa = inicios.Value![cadastro.Lido.ChamadaId].Recusa()
              where recusa is not null
              select cadastro.Pedido.Recusado(recusa);
    }

    private static IEnumerable<FieldError> RecusasPorEstaremConcluidos(List<Encontrado> encontrados) =>
        from cadastro in encontrados
        let recusa = cadastro.Avaliacao.RecusaPorEstarConcluido()
        where recusa is not null
        select cadastro.Pedido.Recusado(recusa);

    private async Task<IEnumerable<FieldError>> RecusasPeloDestinoAsync(List<Encontrado> encontrados, DesignacaoNaBanca destino,
        CancellationToken cancellationToken)
    {
        List<(Encontrado Cadastro, DomainError? Recusa)> conferidos =
            [.. encontrados.Select(cadastro => (cadastro, cadastro.Avaliacao.RecusaParaAtribuir(destino)))];
        int emAnalise = await avaliacoes.ContarDaDesignacaoAsync(destino.Id, cancellationToken).ConfigureAwait(false);
        DomainError? doLimite = DistribuicaoDosCadastrosDaBanca.RecusaDoLimiteAoAtribuir(
            [.. conferidos.Where(static item => item.Recusa is null).Select(static item => item.Cadastro.Distribuicao)], emAnalise);
        IEnumerable<FieldError> dosCadastros = conferidos.Where(static item => item.Recusa is not null)
            .Select(static item => item.Cadastro.Pedido.Recusado(item.Recusa!));
        return doLimite is null ? dosCadastros : dosCadastros.Append(new(null, doLimite));
    }
}
