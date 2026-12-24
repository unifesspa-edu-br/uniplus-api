namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class AssumirCadastroCommandHandler
{
    public static async Task<Result<CadastroAssumidoDto>> Handle(AssumirCadastroCommand command, TravasDoCadastro travas,
        AssuncaoDoCadastro assuncao, AutoriaDoAto autoria, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(travas);
        ArgumentNullException.ThrowIfNull(assuncao);
        ArgumentNullException.ThrowIfNull(autoria);
        PessoaDaBanca pessoa = autoria.Autora();
        await travas.TomarAsync(command.AtoAutorizado, command.ProcessoSeletivoId, command.AvaliacaoId, pessoa, cancellationToken).ConfigureAwait(false);
        return await assuncao.AssumirAsync(command, pessoa, autoria.Agora(), cancellationToken).ConfigureAwait(false);
    }
}
