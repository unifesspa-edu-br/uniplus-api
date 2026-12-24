namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Monta o que a lista mostra de cada cadastro: o número da inscrição, o nome de exibição, a modalidade, a chamada, a situação e com quem
/// ele está. O nome é decifrado só das inscrições pedidas; quem chama já decidiu e registrou o acesso a elas.
/// </summary>
public sealed class ProjecaoDosCadastros(IDesignacoesDeQuemAvaliaRepository designacoes, INumerosDasInscricoes numeros,
    IIdentificacaoDasInscricoes identificacao)
{
    internal async Task<IReadOnlyList<CadastroDaBancaDto>> ProjetarAsync(LeitorDosCadastros leitor, IReadOnlyList<CadastroRecebido> cadastros,
        IReadOnlyDictionary<Guid, ConfiguracaoVigente> versoes, CancellationToken cancellationToken)
    {
        if (cadastros.Count == 0)
        {
            return [];
        }

        IReadOnlyDictionary<Guid, string> nomes = await LerNomesAsync(cadastros[0].Encaminhamento.ProcessoSeletivoId, cadastros, cancellationToken)
            .ConfigureAwait(false);
        return await ProjetarAsync(leitor, cadastros, versoes, nomes, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>O nome de exibição de cada inscrição dos cadastros; quem chama já registrou o acesso que a leitura exige.</summary>
    internal Task<IReadOnlyDictionary<Guid, string>> LerNomesAsync(
        Guid processoId, IReadOnlyList<CadastroRecebido> cadastros, CancellationToken cancellationToken) =>
        identificacao.LerNomesAsync(processoId, InscricoesDe(cadastros), cancellationToken);

    /// <summary>A mesma montagem para quem já leu os nomes, que assim não são decifrados de novo.</summary>
    internal async Task<IReadOnlyList<CadastroDaBancaDto>> ProjetarAsync(LeitorDosCadastros leitor, IReadOnlyList<CadastroRecebido> cadastros,
        IReadOnlyDictionary<Guid, ConfiguracaoVigente> versoes, IReadOnlyDictionary<Guid, string> nomes, CancellationToken cancellationToken)
    {
        if (cadastros.Count == 0)
        {
            return [];
        }

        IReadOnlyDictionary<Guid, string?> avaliadores = await AvaliadoresAsync(leitor, cadastros, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, string> daInscricao = await numeros
            .LerAsync(cadastros[0].Encaminhamento.ProcessoSeletivoId, InscricoesDe(cadastros), cancellationToken).ConfigureAwait(false);
        return [.. cadastros.Select(cadastro => Item(leitor, cadastro, versoes[cadastro.Encaminhamento.VersaoConfiguracaoId],
            daInscricao[cadastro.Encaminhamento.InscricaoId], nomes.GetValueOrDefault(cadastro.Encaminhamento.InscricaoId), avaliadores))];
    }

    private static CadastroDaBancaDto Item(LeitorDosCadastros leitor, CadastroRecebido cadastro, ConfiguracaoVigente versao,
        string numero, string? nome, IReadOnlyDictionary<Guid, string?> avaliadores) => new(
        cadastro.Avaliacao.Id,
        numero,
        nome,
        ModalidadesDaVersao.Projetar(versao, cadastro.Encaminhamento.ModalidadeDeOrigemCodigo),
        new(cadastro.Encaminhamento.ChamadaId, cadastro.Encaminhamento.NumeroDaChamada.Valor),
        cadastro.Avaliacao.Situacao.Codigo(),
        leitor.EstaCom(cadastro.Avaliacao),
        AtribuidaA(cadastro.Avaliacao, avaliadores));

    private static Guid[] InscricoesDe(IReadOnlyList<CadastroRecebido> cadastros) =>
        [.. cadastros.Select(static cadastro => cadastro.Encaminhamento.InscricaoId).Distinct()];

    private async Task<IReadOnlyDictionary<Guid, string?>> AvaliadoresAsync(
        LeitorDosCadastros leitor, IReadOnlyList<CadastroRecebido> cadastros, CancellationToken cancellationToken)
    {
        Guid[] atribuidas = [.. cadastros.Select(static cadastro => cadastro.Avaliacao.DesignacaoId).OfType<Guid>().Distinct()];
        return atribuidas.Length == 0
            ? new Dictionary<Guid, string?>()
            : await designacoes.ObterNomesAsync(atribuidas, leitor.BancaId, cancellationToken).ConfigureAwait(false);
    }

    private static AvaliadorDoCadastroDto? AtribuidaA(AvaliacaoDaConvocacao avaliacao, IReadOnlyDictionary<Guid, string?> avaliadores) =>
        avaliacao.DesignacaoId is { } designacao && avaliadores.TryGetValue(designacao, out string? nome) ? new(designacao, nome) : null;
}
