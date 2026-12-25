namespace Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

/// <summary>Informa à mão o link da entrevista, o da discussão ou os dois, de uma sessão da banca.</summary>
public sealed record InformarLinksDaSessaoCommand(SessaoAAlterar Sessao, LinksPedidos Links) : ICommand<Result<SessaoDaBancaGravadaDto>>
{
    // A impressão padrão do registro não mostra os links.
    public override string ToString() => nameof(InformarLinksDaSessaoCommand);
}
