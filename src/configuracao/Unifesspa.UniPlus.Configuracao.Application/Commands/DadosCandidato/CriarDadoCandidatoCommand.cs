namespace Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Cadastro de dado declarado pelo administrador (ADR-0136). Os eixos chegam como token canônico
/// UPPER_SNAKE; o vínculo ao campo de formulário é gerado a partir do código.
/// </summary>
public sealed record CriarDadoCandidatoCommand(
    string Codigo,
    string Nome,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? Descricao,
    [property: AceitaCodigosDe<TipoDoDado>] string Dominio,
    [property: AceitaCodigosDe<QuantidadeDeValores>] string Cardinalidade,
    string PontoResolucao,
    [property: AceitaCodigosDe<EscopoDado>] string Escopo,
    [property: AceitaCodigosDe<ClassificacaoDeProtecao>] string ClassificacaoProtecao,
    string FinalidadeTratamento,
    [property: AceitaCodigosDe<HipoteseLegalTratamento>] string HipoteseLegal,
    [property: AceitaCodigosDe<FonteValoresDado>] string? FonteValores = null,
    [property: AceitaCodigosDe<FormatoTexto>] string? Formato = null,
    [property: AceitaCodigosDe<ComponenteDeExibicao>] string? ComponenteExibicao = null) : ICommand<Result<Guid>>;
