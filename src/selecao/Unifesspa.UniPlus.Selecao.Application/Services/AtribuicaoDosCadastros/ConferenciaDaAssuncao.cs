namespace Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record AssuncaoConferida(AvaliacaoDaConvocacao? Avaliacao, IReadOnlyList<FieldError> Recusas);

/// <summary>
/// Reúne, na ordem do contrato, as recusas de quem assume um cadastro. A forma de atribuição, o papel da banca e o limite são os da versão
/// que a chamada segue, e não os da versão vigente. O cadastro não encontrado e a falha ao ler o período de envio
/// impedem as conferências que dependem deles, e o já atribuído impede a da reserva.
/// </summary>
public sealed class ConferenciaDaAssuncao(IProcessoSeletivoRepository processos, BuscaDoCadastroSobTrava busca,
    IAvaliacoesDaConvocacaoRepository avaliacoes, ConferenciaDoMomentoDeAssumir doMomento, ReservaDosCadastros reservas)
{
    internal async Task<AssuncaoConferida> ConferirAsync(AssumirCadastroCommand pedido, DesignacaoNaBanca designacao,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        DomainError? daVersao = await ConfiguracaoDaBancaDoAto.RecusaDaVersaoAsync(
            processos, pedido.AtoAutorizado, pedido.ProcessoSeletivoId, instante, cancellationToken).ConfigureAwait(false);
        CadastroEncontrado? cadastro = await busca.EncontrarAsync(pedido.AtoAutorizado, pedido.ProcessoSeletivoId,
            pedido.AvaliacaoId, BancaEmQueSeAssumeCadastro.Buscar, cancellationToken).ConfigureAwait(false);
        IEnumerable<DomainError?> doCadastro = cadastro is null
            ? [AvaliacaoDaConvocacaoErrors.NaoEncontrada()]
            : await RecusasDoCadastroAsync(pedido.ProcessoSeletivoId, cadastro, designacao, instante, cancellationToken).ConfigureAwait(false);
        return new(cadastro?.Avaliacao, [.. doCadastro.Prepend(daVersao).OfType<DomainError>().Select(static recusa => new FieldError(null, recusa))]);
    }

    private async Task<IEnumerable<DomainError?>> RecusasDoCadastroAsync(Guid processoId, CadastroEncontrado cadastro,
        DesignacaoNaBanca designacao, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<DomainError>> doMomentoDeAssumir = await doMomento
            .ConferirAsync(processoId, cadastro.Banca, cadastro.Lido, instante, cancellationToken).ConfigureAwait(false);
        return doMomentoDeAssumir.IsFailure
            ? [doMomentoDeAssumir.Error]
            : [.. doMomentoDeAssumir.Value!,
                .. await RecusasDaDistribuicaoAsync(cadastro, designacao, instante, cancellationToken).ConfigureAwait(false)];
    }

    private async Task<IReadOnlyList<DomainError?>> RecusasDaDistribuicaoAsync(CadastroEncontrado cadastro,
        DesignacaoNaBanca designacao, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        DomainError? jaAtribuida = cadastro.Avaliacao.RecusaParaAssumir();
        DomainError? reservada = jaAtribuida is null
            ? await RecusaDaReservaAsync(cadastro, designacao, instante, cancellationToken).ConfigureAwait(false)
            : null;
        int emAnalise = await avaliacoes.ContarDaDesignacaoAsync(designacao.Id, cancellationToken).ConfigureAwait(false);
        DistribuicaoDosCadastrosDaBanca distribuicao = cadastro.Banca.Distribuicao;
        return [distribuicao.RecusaDaFormaAoAssumir(), jaAtribuida, reservada, distribuicao.RecusaDoLimiteAoAssumir(emAnalise)];
    }

    private async Task<DomainError?> RecusaDaReservaAsync(CadastroEncontrado cadastro,
        DesignacaoNaBanca designacao, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, ReservaDoCadastro> reservados = await reservas.LerAsync(designacao.BancaId,
            [new(cadastro.Avaliacao.Id, cadastro.Lido.ConvocacaoId, cadastro.Versao)], instante, cancellationToken).ConfigureAwait(false);
        return reservados.GetValueOrDefault(cadastro.Avaliacao.Id)?.RecusaParaAssumir(designacao.Id);
    }
}
