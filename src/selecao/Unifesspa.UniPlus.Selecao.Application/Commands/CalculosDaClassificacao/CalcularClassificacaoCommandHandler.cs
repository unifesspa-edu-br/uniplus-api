namespace Unifesspa.UniPlus.Selecao.Application.Commands.CalculosDaClassificacao;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public static class CalcularClassificacaoCommandHandler
{
    public static async Task<Result<RegistroDaClassificacao>> Handle(CalcularClassificacaoCommand command, IProcessoSeletivoRepository processos,
        ConfiguracaoVigenteDoProcesso configuracoes, CalculoDaClassificacaoDoItem calculo, IUserContext usuario, TimeProvider relogio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(configuracoes);
        ArgumentNullException.ThrowIfNull(calculo);
        ArgumentNullException.ThrowIfNull(usuario);
        ArgumentNullException.ThrowIfNull(relogio);
        await processos.TravarParaCalcularAClassificacaoAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        DateTimeOffset instante = relogio.GetUtcNow().TruncadoEmMicrossegundos();
        Result<ConfiguracaoVigente> vigente = NaVersaoAutorizada(command,
            await configuracoes.LerAsync(command.ProcessoSeletivoId, instante, cancellationToken).ConfigureAwait(false));
        if (vigente.IsFailure) return Result<RegistroDaClassificacao>.Failure(vigente.Error!);
        return await calculo.CalcularAsync(command.ProcessoSeletivoId, command.Item.ProdutoId, vigente.Value!,
            new(usuario.UserId!, usuario.NomeCompleto, instante), cancellationToken).ConfigureAwait(false);
    }

    // Uma retificação pode ter mudado a unidade responsável pela fase depois da decisão de acesso.
    private static Result<ConfiguracaoVigente> NaVersaoAutorizada(CalcularClassificacaoCommand command, Result<ConfiguracaoVigente> vigente) =>
        vigente.IsSuccess && vigente.Value!.VersaoConfiguracaoId != command.Item.VersaoConfiguracaoId
            ? Result<ConfiguracaoVigente>.Failure(AtoAutorizadoDaBanca.ConfiguracaoMudou)
            : vigente;
}
