namespace Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed record ConcluirPreAnaliseCommand(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, Guid AvaliacaoId,
    PrecondicaoIfMatch Precondicao, string? VersaoDasMarcacoes, ConclusaoInformada Conclusao)
    : ICommand<Result<PreAnaliseConcluidaDto>>
{
    // A conclusão é dado protegido: a impressão padrão do comando o levaria aos logs.
    public override string ToString() => nameof(ConcluirPreAnaliseCommand);
}
