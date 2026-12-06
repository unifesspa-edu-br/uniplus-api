namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Leituras;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.FasesDoCronogramaDeTeste;

/// <summary>Montagem comum dos testes da regra de homologação da fase: condição, alternativa, regra, cenário e leitura das recusas.</summary>
internal static class ApoioDaRegraDeHomologacaoDeTeste
{
    internal const string CampoDaRegra = "fases[0].regraDeHomologacao";
    internal const string TipoDoRetornoDoInep = "RESULTADO_NO_RETORNO_DO_INEP";
    internal const string DadoDoVocabulario = "DECLARA_IRPF_MEMBRO_FAMILIA";

    internal static CondicaoDeHomologacaoInput Condicao(
        string? tipo = TipoDoRetornoDoInep, int? edicao = 2026, string? motivo = "SEM_RESULTADO_INEP",
        IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>>? enquadramento = null) => new(tipo, edicao, motivo, enquadramento);

    internal static AlternativaDeCondicoesInput Alternativa(params CondicaoDeHomologacaoInput[] condicoes) => new(condicoes);

    internal static RegraDeHomologacaoInput Regra(string? resultado = AtoDaClassificacao, params AlternativaDeCondicoesInput[] alternativas) =>
        new(resultado, alternativas);

    internal static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> Enquadramento(string dado, bool valor = true) =>
        [[new CondicaoPrecondicaoInput(dado, "IGUAL", JsonSerializer.SerializeToElement(valor))]];

    internal static DadoCandidatoView Dado(string codigo) => new(
        Guid.CreateVersion7(), codigo, "Declara imposto de renda", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.SimOuNao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico), null, "INSCRICAO",
        $"CAMPO_FORMULARIO:{codigo}", null, null, Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)),
        FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
    { Dependencias = [] };

    internal static CenarioDoCronogramaDeFases Cenario() =>
        CenarioDoCronogramaDeFases.EmRascunho().ComTipoDeAto(TipoAtoDaClassificacao()).ComDadosNoCatalogo(Dado(DadoDoVocabulario));
    internal static FaseCronogramaInput Fase(CenarioDoCronogramaDeFases cenario, RegraDeHomologacaoInput? regra) =>
        cenario.CadastrarFase(TipoFaseDoResultadoFinal()) with { RegraDeHomologacao = regra };

    internal static (string? Campo, string Codigo)[] Recusas(Result resultado) =>
        [.. resultado.Errors.Select(static e => (e.Field, e.Error.Code))];
}
