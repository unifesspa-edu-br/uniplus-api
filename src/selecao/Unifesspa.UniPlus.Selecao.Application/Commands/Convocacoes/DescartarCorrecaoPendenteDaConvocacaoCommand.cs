namespace Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;

using Kernel.Results;

using Services.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>Descarta o que se mudou nos arquivos de um formulário da convocação depois do envio e ainda não foi enviado.</summary>
public sealed record DescartarCorrecaoPendenteDaConvocacaoCommand(Guid ProcessoSeletivoId, FormularioPedido Formulario)
    : ICommand<Result>;
