namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

/// <summary>
/// Monta o que a lista mostra de cada cadastro: o número da inscrição, o nome de exibição, a modalidade, a chamada, a situação e com quem
/// ele está. O nome é decifrado só das inscrições pedidas; quem chama já decidiu e registrou o acesso a elas.
/// </summary>
public sealed class ProjecaoDosCadastros(IDesignacoesDeQuemAvaliaRepository designacoes, INumerosDasInscricoes numeros,
    IIdentificacaoDasInscricoes identificacao, ReservaDosCadastros reservas, TimeProvider relogio)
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

        IReadOnlyDictionary<Guid, ReservaDoCadastro> reservados = await reservas.LerAsync(
            leitor.BancaId, Livres(leitor, cadastros, versoes), relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, string?> avaliadores = await AvaliadoresAsync(
            leitor, cadastros, reservados.Values, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, string> daInscricao = await numeros
            .LerAsync(cadastros[0].Encaminhamento.ProcessoSeletivoId, InscricoesDe(cadastros), cancellationToken).ConfigureAwait(false);
        return [.. cadastros.Select(cadastro => ItemComReserva(leitor, cadastro, versoes[cadastro.Encaminhamento.VersaoConfiguracaoId],
            daInscricao[cadastro.Encaminhamento.InscricaoId], nomes.GetValueOrDefault(cadastro.Encaminhamento.InscricaoId),
            avaliadores, reservados.GetValueOrDefault(cadastro.Avaliacao.Id)))];
    }

    private static CadastroDaBancaDto ItemComReserva(LeitorDosCadastros leitor, CadastroRecebido cadastro, ConfiguracaoVigente versao,
        string numero, string? nome, IReadOnlyDictionary<Guid, string?> avaliadores, ReservaDoCadastro? reserva)
    {
        CadastroDaBancaDto item = Item(leitor, cadastro, versao, numero, nome, avaliadores);
        return leitor.DecidePorVotacao(cadastro.Encaminhamento)
            ? item with { Reservado = null, ReservadoAMim = null }
            : ComAReserva(item, leitor, reserva, avaliadores);
    }

    private static CadastroDaBancaDto Item(LeitorDosCadastros leitor, CadastroRecebido cadastro, ConfiguracaoVigente versao,
        string numero, string? nome, IReadOnlyDictionary<Guid, string?> avaliadores) => new(
        cadastro.Avaliacao.Id,
        numero,
        nome,
        ModalidadesDaVersao.Projetar(versao, cadastro.Encaminhamento.ModalidadeDeOrigemCodigo),
        new(cadastro.Encaminhamento.ChamadaId, cadastro.Encaminhamento.NumeroDaChamada.Valor),
        leitor.SituacaoDe(cadastro).Codigo(),
        leitor.EstaCom(cadastro.Avaliacao),
        AtribuidaA(cadastro.Avaliacao, avaliadores));

    private static Guid[] InscricoesDe(IReadOnlyList<CadastroRecebido> cadastros) =>
        [.. cadastros.Select(static cadastro => cadastro.Encaminhamento.InscricaoId).Distinct()];

    private static CadastroLivre[] Livres(LeitorDosCadastros leitor, IReadOnlyList<CadastroRecebido> cadastros,
        IReadOnlyDictionary<Guid, ConfiguracaoVigente> versoes) =>
        [.. cadastros.Where(cadastro => cadastro.Avaliacao.DesignacaoId is null && !leitor.DecidePorVotacao(cadastro.Encaminhamento))
            .Select(cadastro => new CadastroLivre(cadastro.Avaliacao.Id, cadastro.Encaminhamento.ConvocacaoId,
                versoes[cadastro.Encaminhamento.VersaoConfiguracaoId].Configuracao))];

    internal static CadastroDaBancaDto ComAReserva(CadastroDaBancaDto cadastro, LeitorDosCadastros leitor, ReservaDoCadastro? reserva,
        IReadOnlyDictionary<Guid, string?> avaliadores) => reserva is null
        ? cadastro
        : cadastro with
        {
            Reservado = true,
            ReservadoAMim = reserva.ReservadoA(leitor.DesignacaoId),
            ReservadoA = [.. reserva.Designacoes.Select(designacao => new AvaliadorDoCadastroDto(designacao, avaliadores.GetValueOrDefault(designacao)))],
        };

    private async Task<IReadOnlyDictionary<Guid, string?>> AvaliadoresAsync(LeitorDosCadastros leitor,
        IReadOnlyList<CadastroRecebido> cadastros, IEnumerable<ReservaDoCadastro> reservados, CancellationToken cancellationToken)
    {
        Guid[] aNomear = [.. cadastros.Select(static cadastro => cadastro.Avaliacao.DesignacaoId).OfType<Guid>()
            .Concat(reservados.SelectMany(static reserva => reserva.Designacoes)).Distinct()];
        return aNomear.Length == 0
            ? new Dictionary<Guid, string?>()
            : await designacoes.ObterNomesAsync(aNomear, leitor.BancaId, cancellationToken).ConfigureAwait(false);
    }

    private static AvaliadorDoCadastroDto? AtribuidaA(AvaliacaoDaConvocacao avaliacao, IReadOnlyDictionary<Guid, string?> avaliadores) =>
        avaliacao.DesignacaoId is { } designacao && avaliadores.TryGetValue(designacao, out string? nome) ? new(designacao, nome) : null;
}
