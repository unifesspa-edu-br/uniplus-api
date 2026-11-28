namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TiposConceito;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;

/// <remarks>
/// O código não integra o comando porque é imutável. A <c>Definicao</c> é a mesma que a resposta devolve, com a
/// <c>Natureza</c> igual a <c>definicao.natureza.codigo</c>, e os valores categóricos enviados substituem em bloco os que o
/// tipo tinha.
/// </remarks>
public sealed record AtualizarTipoConceitoCommand(
    Guid Id,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    DefinicaoDoTipoConceitoInput? Definicao) : ICommand<Result>;
