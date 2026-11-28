namespace Unifesspa.UniPlus.Configuracao.Application.Commands.FatosCandidato;

using System.ComponentModel;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Corpo do acréscimo de um valor de domínio a um fato.</summary>
public sealed record ValorDominioInput(
    string Codigo,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    int? Ordem,
    string? Descricao = null,
    string? Orientacao = null);
