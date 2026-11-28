namespace Unifesspa.UniPlus.OrganizacaoInstitucional.Application.Commands.Enderecos;

using System.ComponentModel;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// Snapshot de cidade do endereço no payload de entrada (ADR-0096): trio
/// composto pelo front a partir da resolução do CEP. A proveniência/frescura
/// não viaja — é carimbada server-side.
/// Mantido byte-equivalente à cópia do módulo Configuração (ADR-0035).
/// </summary>
public sealed record CidadeReferenciaInput(
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? CodigoIbge,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? Nome,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? Uf);
