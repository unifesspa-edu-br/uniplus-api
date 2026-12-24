namespace Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;

using Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Domain.ValueObjects;

using DTOs.AnaliseDosCadastros;

using Kernel.Results;

using Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>Registra o parecer sobre o cadastro inteiro, com a decisão de cada documento.</summary>
public sealed record RegistrarParecerDaBancaCommand(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, Guid AvaliacaoId,
    PrecondicaoIfMatch Precondicao, string? VersaoDasMarcacoes, ParecerInformado Parecer) : ICommand<Result<ParecerRegistradoDto>>
{
    // O parecer é dado protegido: a impressão padrão do comando o levaria aos logs.
    public override string ToString() => nameof(RegistrarParecerDaBancaCommand);
}
