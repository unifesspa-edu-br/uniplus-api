namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Enderecos;

using System.ComponentModel;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// Snapshot de cidade do endereço no payload de entrada (ADR-0096): trio
/// composto pelo front a partir da resolução do CEP. A proveniência/frescura
/// não viaja — é carimbada server-side.
/// </summary>
public sealed record CidadeReferenciaInput(
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? CodigoIbge,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? Nome,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? Uf);
