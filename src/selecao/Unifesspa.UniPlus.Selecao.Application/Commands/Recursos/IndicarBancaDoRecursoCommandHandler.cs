namespace Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

public static class IndicarBancaDoRecursoCommandHandler
{
    public static async Task<Result> Handle(IndicarBancaDoRecursoCommand command, EncaminhamentoPelaUnidade encaminhamento,
        IVerificadorDeAcesso verificador, AutoriaDoAto autoria, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(encaminhamento);
        ArgumentNullException.ThrowIfNull(verificador);
        ArgumentNullException.ThrowIfNull(autoria);
        if (command.BancaId is not { } banca || banca == Guid.Empty)
        {
            return Result.ValidationFailure([new("bancaId", new DomainError(CodigosDeValidacao.Obrigatorio, "Informe a banca."))]);
        }

        return await encaminhamento.IndicarAsync(verificador, command.Alvo, banca, autoria.Autora(), cancellationToken).ConfigureAwait(false);
    }
}
