namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Procura cadastros da banca pelo número da inscrição ou pelo nome. O nome é gravado cifrado, então a busca por nome decifra o de
/// todos os cadastros que atendem aos filtros: o pedido fica registrado na banca antes disso. Cada inscrição mostrada tem o seu
/// registro antes de a resposta sair (ADR-0153).
/// </summary>
public sealed class BuscaNosCadastros(ICadastrosDaBancaReader reader, ConfiguracaoVigenteDoProcesso configuracoes,
    ProjecaoDosCadastros projecao, VotacaoNaListaDeCadastros votacao, AcessoAsInscricoesExibidas exibidas, IVerificadorDeAcesso verificador)
{
    private const int MaximoDeItens = 100;

    internal async Task<Result<ResultadoDaBuscaNosCadastrosDto>> BuscarAsync(
        BuscarCadastrosDaBancaQuery query, LeitorDosCadastros leitor, CancellationToken cancellationToken)
    {
        Result<CriteriosDaBusca> criterios = CriteriosDaBusca.De(query.Pedido);
        if (criterios.IsFailure) return Result<ResultadoDaBuscaNosCadastrosDto>.ValidationFailure(criterios.Errors);

        FiltroDeCadastros filtro = query.Pedido.AtribuidaAMim ? leitor.SoOsDele(criterios.Value!.Filtro) : criterios.Value!.Filtro;
        CadastrosAchados achados = criterios.Value.Termo.TrechoDoNumero is { } trecho
            ? new(await reader.ListarPorNumeroAsync(leitor.Visiveis, filtro, trecho, MaximoDeItens + 1, cancellationToken).ConfigureAwait(false), Nomes: null)
            : await PorNomeAsync(query.ProcessoSeletivoId, leitor, criterios.Value with { Filtro = filtro }, cancellationToken).ConfigureAwait(false);
        return Result<ResultadoDaBuscaNosCadastrosDto>.Success(
            await ApresentarAsync(query.ProcessoSeletivoId, leitor, achados, cancellationToken).ConfigureAwait(false));
    }

    private async Task<CadastrosAchados> PorNomeAsync(
        Guid processoId, LeitorDosCadastros leitor, CriteriosDaBusca criterios, CancellationToken cancellationToken)
    {
        await verificador.RegistrarDesfechoAsync([leitor.Decisao], IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<CadastroRecebido> filtrados = await reader.ListarTodosAsync(leitor.Visiveis, criterios.Filtro, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, string> nomes = await projecao.LerNomesAsync(processoId, filtrados, cancellationToken).ConfigureAwait(false);
        return new([.. ComONome(filtrados, nomes, criterios.Termo).Take(MaximoDeItens + 1)], nomes);
    }

    private static IEnumerable<CadastroRecebido> ComONome(
        IReadOnlyList<CadastroRecebido> cadastros, IReadOnlyDictionary<Guid, string> nomes, TermoDaBuscaNosCadastros termo) =>
        cadastros.Where(cadastro => nomes.TryGetValue(cadastro.Encaminhamento.InscricaoId, out string? nome) && termo.ApareceNoNome(nome));

    private async Task<ResultadoDaBuscaNosCadastrosDto> ApresentarAsync(
        Guid processoId, LeitorDosCadastros leitor, CadastrosAchados achados, CancellationToken cancellationToken)
    {
        CadastroRecebido[] mostrados = [.. achados.Cadastros.Take(MaximoDeItens)];
        await exibidas.RegistrarAsync(leitor.Decisao, mostrados.Select(static item => item.Encaminhamento.InscricaoId), cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, ConfiguracaoVigente> versoes = await ConfiguracaoDaBancaDoAto.VersoesDasChamadasAsync(configuracoes,
            processoId, mostrados.Select(static item => item.Encaminhamento.VersaoConfiguracaoId), cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, string> nomes = achados.Nomes
            ?? await projecao.LerNomesAsync(processoId, mostrados, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<CadastroDaBancaDto> itens = await projecao.ProjetarAsync(leitor, mostrados, versoes, nomes, cancellationToken).ConfigureAwait(false);
        itens = await votacao.AcrescentarAsync(leitor, mostrados, versoes, itens, cancellationToken).ConfigureAwait(false);
        return new(itens, achados.Cadastros.Count > MaximoDeItens);
    }

    /// <summary>Um cadastro além do máximo mostra que há mais; os nomes vêm preenchidos quando a busca já os leu.</summary>
    private sealed record CadastrosAchados(IReadOnlyList<CadastroRecebido> Cadastros, IReadOnlyDictionary<Guid, string>? Nomes);
}
