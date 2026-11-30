namespace Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;

using System.ComponentModel;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Corpo da edição de um dado: o nome, a descrição e o componente de exibição, que são a apresentação do dado e
/// os campos editáveis também no dado de sistema. Sem componente, o dado volta ao padrão.
/// </summary>
public sealed record DescritivoDoDadoInput(
    string Nome,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? Descricao,
    [property: AceitaCodigosDe<ComponenteDeExibicao>] string? ComponenteExibicao = null);
