namespace Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal sealed record AssuncaoConferida(AvaliacaoDaConvocacao? Avaliacao, IReadOnlyList<FieldError> Recusas);

/// <summary>
/// Reúne, na ordem do contrato, as recusas de quem assume um cadastro. A forma de atribuição, o papel da banca e o limite são os da versão
/// que a chamada segue, e não os da versão vigente. Só o cadastro não encontrado impede as conferências que dependem dele.
/// </summary>
public sealed class ConferenciaDaAssuncao(IProcessoSeletivoRepository processos, ConfiguracaoVigenteDoProcesso configuracoes,
    IAvaliacoesDaConvocacaoRepository avaliacoes)
{
    internal async Task<AssuncaoConferida> ConferirAsync(AssumirCadastroCommand pedido, DesignacaoNaBanca designacao,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        VersaoConfiguracao? vigente = await processos.ObterVersaoVigenteAsync(pedido.ProcessoSeletivoId, instante, cancellationToken).ConfigureAwait(false);
        DomainError? daVersao = pedido.AtoAutorizado.RecusaPorConfiguracaoAlterada(vigente?.Id ?? Guid.Empty);
        CadastroNaBanca? cadastro = await avaliacoes
            .ObterNaBancaAsync(pedido.AvaliacaoId, pedido.AtoAutorizado.Vinculos.BancaId, cancellationToken).ConfigureAwait(false);
        IEnumerable<DomainError?> doCadastro = cadastro is null
            ? [AvaliacaoDaConvocacaoErrors.NaoEncontrada()]
            : await RecusasDoCadastroAsync(pedido, cadastro, designacao, cancellationToken).ConfigureAwait(false);
        return new(cadastro?.Avaliacao, [.. doCadastro.Prepend(daVersao).OfType<DomainError>().Select(static recusa => new FieldError(null, recusa))]);
    }

    private async Task<IEnumerable<DomainError?>> RecusasDoCadastroAsync(AssumirCadastroCommand pedido, CadastroNaBanca cadastro,
        DesignacaoNaBanca designacao, CancellationToken cancellationToken)
    {
        BancaDaEtapa? banca = await BancaDaChamadaAsync(pedido, cadastro.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        if (banca is null)
        {
            return [AvaliacaoDaConvocacaoErrors.NaoEncontrada()];
        }

        int emAnalise = await avaliacoes.ContarDaDesignacaoAsync(designacao.Id, cancellationToken).ConfigureAwait(false);
        return [banca.Distribuicao.RecusaDaFormaAoAssumir(), cadastro.Avaliacao.RecusaParaAssumir(), banca.Distribuicao.RecusaDoLimiteAoAssumir(emAnalise)];
    }

    private async Task<BancaDaEtapa?> BancaDaChamadaAsync(AssumirCadastroCommand pedido, Guid versaoDaChamadaId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> versao = await configuracoes
            .LerDaVersaoAsync(pedido.ProcessoSeletivoId, versaoDaChamadaId, cancellationToken).ConfigureAwait(false);
        return versao.IsSuccess
            ? BancaQueAvaliaCadastros.Buscar(versao.Value!.Configuracao, pedido.AtoAutorizado.Vinculos.BancaId)
            : throw new InvalidOperationException($"A configuração que a chamada segue não pôde ser lida ({versao.Error!.Code}).");
    }
}
