namespace Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

internal sealed record AssuncaoConferida(AvaliacaoDaConvocacao? Avaliacao, IReadOnlyList<FieldError> Recusas);

/// <summary>
/// Reúne, na ordem do contrato, as recusas de quem assume um cadastro. A forma de atribuição, o papel da banca e o limite são os da versão
/// que a chamada segue, e não os da versão vigente. Só o cadastro não encontrado e a falha ao ler o
/// período de envio impedem as conferências que dependem deles.
/// </summary>
public sealed class ConferenciaDaAssuncao(IProcessoSeletivoRepository processos, ConfiguracaoVigenteDoProcesso configuracoes,
    IAvaliacoesDaConvocacaoRepository avaliacoes, InicioDaAnaliseDaConvocacao inicioDaAnalise)
{
    internal async Task<AssuncaoConferida> ConferirAsync(AssumirCadastroCommand pedido, DesignacaoNaBanca designacao,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        DomainError? daVersao = await ConfiguracaoDaBancaDoAto.RecusaDaVersaoAsync(
            processos, pedido.AtoAutorizado, pedido.ProcessoSeletivoId, instante, cancellationToken).ConfigureAwait(false);
        CadastroNaBanca? cadastro = await avaliacoes
            .ObterNaBancaAsync(pedido.AvaliacaoId, pedido.AtoAutorizado.Vinculos.BancaId, cancellationToken).ConfigureAwait(false);
        IEnumerable<DomainError?> doCadastro = cadastro is null
            ? [AvaliacaoDaConvocacaoErrors.NaoEncontrada()]
            : await RecusasDoCadastroAsync(pedido, cadastro, designacao, instante, cancellationToken).ConfigureAwait(false);
        return new(cadastro?.Avaliacao, [.. doCadastro.Prepend(daVersao).OfType<DomainError>().Select(static recusa => new FieldError(null, recusa))]);
    }

    private async Task<IEnumerable<DomainError?>> RecusasDoCadastroAsync(AssumirCadastroCommand pedido, CadastroNaBanca cadastro,
        DesignacaoNaBanca designacao, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        BancaDaEtapa? banca = await ConfiguracaoDaBancaDoAto.BancaDaChamadaAsync(
            configuracoes, pedido.AtoAutorizado, pedido.ProcessoSeletivoId, cadastro.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        return banca is null
            ? [AvaliacaoDaConvocacaoErrors.NaoEncontrada()]
            : await RecusasNaBancaAsync(pedido.ProcessoSeletivoId, cadastro, new(banca, designacao), instante, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IEnumerable<DomainError?>> RecusasNaBancaAsync(Guid processoId, CadastroNaBanca cadastro,
        (BancaDaEtapa Banca, DesignacaoNaBanca Designacao) deQuemAssume, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<InicioDaAnalise> inicio = await inicioDaAnalise.LerDaChamadaAsync(
            processoId, cadastro.ChamadaId, instante, cancellationToken).ConfigureAwait(false);
        if (inicio.IsFailure)
        {
            return [inicio.Error];
        }

        int emAnalise = await avaliacoes.ContarDaDesignacaoAsync(deQuemAssume.Designacao.Id, cancellationToken).ConfigureAwait(false);
        DistribuicaoDosCadastrosDaBanca distribuicao = deQuemAssume.Banca.Distribuicao;
        return [inicio.Value!.Recusa(), distribuicao.RecusaDaFormaAoAssumir(), cadastro.Avaliacao.RecusaParaAssumir(),
            distribuicao.RecusaDoLimiteAoAssumir(emAnalise)];
    }
}
