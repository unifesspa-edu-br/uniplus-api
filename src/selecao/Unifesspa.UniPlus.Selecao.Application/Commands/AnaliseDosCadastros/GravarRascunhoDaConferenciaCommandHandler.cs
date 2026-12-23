namespace Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;

using DTOs.AnaliseDosCadastros;

using Kernel.Results;

using Services.AcessoPelaBanca;
using Services.AnaliseDosCadastros;
using Services.MarcacoesDaConferencia;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

/// <summary>Lê o cadastro e prepara o conteúdo antes de travar qualquer linha; a gravação trava, confere e salva.</summary>

public static class GravarRascunhoDaConferenciaCommandHandler
{
    public static async Task<Result<RascunhoGravadoDto>> Handle(GravarRascunhoDaConferenciaCommand command,
        LeituraDoCadastroAntesDasTravas leitura, PreparoDasMarcacoes preparo, GravacaoDasMarcacoes gravacao, TimeProvider relogio,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(leitura);
        ArgumentNullException.ThrowIfNull(preparo);
        ArgumentNullException.ThrowIfNull(gravacao);
        ArgumentNullException.ThrowIfNull(relogio);
        Result<CadastroLidoAntesDasTravas> lido = await leitura.LerAsync(command.AtoAutorizado, command.ProcessoSeletivoId,
            command.AvaliacaoId, BancaEmQueSeAssumeCadastro.Buscar, cancellationToken).ConfigureAwait(false);
        return lido.IsFailure
            ? Result<RascunhoGravadoDto>.ValidationFailure(lido.Errors)
            : await PrepararEGravarAsync(command, lido.Value!, preparo, gravacao, relogio.GetUtcNow(), cancellationToken)
                .ConfigureAwait(false);
    }

    private static async Task<Result<RascunhoGravadoDto>> PrepararEGravarAsync(GravarRascunhoDaConferenciaCommand command,
        CadastroLidoAntesDasTravas lido, PreparoDasMarcacoes preparo, GravacaoDasMarcacoes gravacao, DateTimeOffset instante,
        CancellationToken cancellationToken)
    {
        MarcacoesPreparadas? preparadas = lido.Documentos is null
            ? null
            : await preparo.PrepararAsync(lido, command.Marcacoes, command.DaPreAnalise ?? AlteracoesDaPreAnalise.Nenhuma, instante,
                cancellationToken).ConfigureAwait(false);
        return await gravacao.GravarAsync(command, lido, preparadas, cancellationToken).ConfigureAwait(false);
    }
}
