namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Como terminou o cálculo que a confirmação inicia, quando nada o recusa.</summary>
internal enum DesfechoDoCalculoAposAConfirmacao
{
    /// <summary>A classificação foi gravada, ou já estava gravada com as mesmas entradas.</summary>
    Calculado,

    /// <summary>Outra confirmação, o que se registrou depois da importação ou uma retificação tirou o valor desta.</summary>
    ConfirmacaoSemValor,

    /// <summary>O primeiro resultado da classificação já foi publicado: outro cálculo só a pedido.</summary>
    ResultadoJaPublicado,
}

/// <summary>Calcula a classificação depois de confirmado o fim da importação das notas, com a autoria de quem confirmou.</summary>
/// <remarks>
/// Não trava: quem chama mantém a trava do processo e a do cálculo da classificação desde antes de ler a versão vigente, e desfaz a
/// transação quando a inscrição muda durante o cálculo.
/// </remarks>
public sealed class CalculoDaClassificacaoAposAConfirmacao(IConfirmacoesDaImportacaoDasNotasRepository confirmacoes,
    ConfiguracaoVigenteDoProcesso configuracoes, LeituraDaConfirmacaoDaImportacaoDasNotas validade,
    LeituraDaOcorrenciaDoItem ocorrencias, CalculoDaClassificacaoDoItem calculo, TimeProvider relogio)
{
    /// <returns>O desfecho, ou todas as causas que impedem o cálculo.</returns>
    internal async Task<Result<DesfechoDoCalculoAposAConfirmacao>> CalcularAsync(
        ImportacaoDasNotasConfirmada mensagem, CancellationToken cancellationToken)
    {
        ConfirmacaoDaImportacaoDasNotas? confirmacao = await confirmacoes.ObterAsync(mensagem.ConfirmacaoId, cancellationToken).ConfigureAwait(false);
        if (confirmacao is null || confirmacao.ProcessoSeletivoId != mensagem.ProcessoSeletivoId) return SemValor();
        DateTimeOffset instante = relogio.GetUtcNow().TruncadoEmMicrossegundos();
        Result<ConfiguracaoVigente> vigente = await configuracoes.LerAsync(mensagem.ProcessoSeletivoId, instante, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure) return Result<DesfechoDoCalculoAposAConfirmacao>.Failure(vigente.Error!);
        Result<bool> vale = await AindaValeAsync(confirmacao, vigente.Value!, cancellationToken).ConfigureAwait(false);
        if (vale.IsFailure) return Result<DesfechoDoCalculoAposAConfirmacao>.Failure(vale.Error!);
        return vale.Value
            ? await CalcularDoPrimeiroResultadoAsync(confirmacao, vigente.Value!, instante, cancellationToken).ConfigureAwait(false)
            : SemValor();
    }

    private async Task<Result<bool>> AindaValeAsync(
        ConfirmacaoDaImportacaoDasNotas confirmacao, ConfiguracaoVigente vigente, CancellationToken cancellationToken)
    {
        Result<JanelaDaInscricao> periodo = JanelaDaInscricao.Da(vigente.Configuracao, vigente.Dados);
        if (periodo.IsFailure) return Result<bool>.Failure(periodo.Error!);
        ConfirmacaoDaImportacaoDasNotas? queVale = await validade.ObterAQueValeAsync(
            confirmacao.ProcessoSeletivoId, confirmacao.EtapaProcessoId, periodo.Value!.Fim, cancellationToken).ConfigureAwait(false);
        return Result<bool>.Success(queVale?.Id == confirmacao.Id);
    }

    private async Task<Result<DesfechoDoCalculoAposAConfirmacao>> CalcularDoPrimeiroResultadoAsync(
        ConfirmacaoDaImportacaoDasNotas confirmacao, ConfiguracaoVigente vigente, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        if (PublicacaoDoResultadoDaClassificacao.ItemDoPrimeiroResultado(vigente.Configuracao) is not { } item)
            return Result<DesfechoDoCalculoAposAConfirmacao>.Failure(ConferenciaDaConfiguracaoDoCalculo.EditalSemPublicacaoDoResultado);
        Result<bool> publicado = await ocorrencias.JaPublicadoAsync(confirmacao.ProcessoSeletivoId, item, vigente, cancellationToken).ConfigureAwait(false);
        if (publicado.IsFailure) return Result<DesfechoDoCalculoAposAConfirmacao>.Failure(publicado.Error!);
        if (publicado.Value) return Result<DesfechoDoCalculoAposAConfirmacao>.Success(DesfechoDoCalculoAposAConfirmacao.ResultadoJaPublicado);
        Result<RegistroDaClassificacao> registro = await calculo.CalcularAsync(confirmacao.ProcessoSeletivoId, item, vigente,
            new(confirmacao.ConfirmadaPorConta, confirmacao.ConfirmadaPorNome, instante), cancellationToken).ConfigureAwait(false);
        return registro.IsSuccess
            ? Result<DesfechoDoCalculoAposAConfirmacao>.Success(DesfechoDoCalculoAposAConfirmacao.Calculado)
            : Result<DesfechoDoCalculoAposAConfirmacao>.ValidationFailure(registro.Errors);
    }

    private static Result<DesfechoDoCalculoAposAConfirmacao> SemValor() =>
        Result<DesfechoDoCalculoAposAConfirmacao>.Success(DesfechoDoCalculoAposAConfirmacao.ConfirmacaoSemValor);
}
