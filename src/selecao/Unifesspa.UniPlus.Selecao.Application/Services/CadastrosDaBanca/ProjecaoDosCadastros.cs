namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Monta o que a lista mostra de cada cadastro. A inscrição e a pessoa candidata nunca saem, e com quem o cadastro está só é lido para
/// quem conduz a banca.
/// </summary>
public sealed class ProjecaoDosCadastros(IDesignacoesDeQuemAvaliaRepository designacoes)
{
    internal async Task<IReadOnlyList<CadastroDaBancaDto>> ProjetarAsync(LeitorDosCadastros leitor, IReadOnlyList<CadastroRecebido> cadastros,
        IReadOnlyDictionary<Guid, ConfiguracaoVigente> versoes, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, string?> nomes = await NomesAsync(leitor, cadastros, cancellationToken).ConfigureAwait(false);
        return [.. cadastros.Select(cadastro => new CadastroDaBancaDto(
            cadastro.Avaliacao.Id,
            ModalidadesDaVersao.Projetar(versoes[cadastro.Encaminhamento.VersaoConfiguracaoId], cadastro.Encaminhamento.ModalidadeDeOrigemCodigo),
            new(cadastro.Encaminhamento.ChamadaId, cadastro.Encaminhamento.NumeroDaChamada.Valor),
            cadastro.Avaliacao.Situacao.Codigo(),
            leitor.EstaCom(cadastro.Avaliacao),
            AtribuidaA(cadastro.Avaliacao, nomes)))];
    }

    private async Task<IReadOnlyDictionary<Guid, string?>> NomesAsync(
        LeitorDosCadastros leitor, IReadOnlyList<CadastroRecebido> cadastros, CancellationToken cancellationToken)
    {
        Guid[] atribuidas = leitor.Conduz
            ? [.. cadastros.Select(static cadastro => cadastro.Avaliacao.DesignacaoId).OfType<Guid>().Distinct()] : [];
        return atribuidas.Length == 0
            ? new Dictionary<Guid, string?>()
            : await designacoes.ObterNomesAsync(atribuidas, leitor.BancaId, cancellationToken).ConfigureAwait(false);
    }

    private static AvaliadorDoCadastroDto? AtribuidaA(AvaliacaoDaConvocacao avaliacao, IReadOnlyDictionary<Guid, string?> nomes) =>
        avaliacao.DesignacaoId is { } designacao && nomes.TryGetValue(designacao, out string? nome) ? new(designacao, nome) : null;
}
