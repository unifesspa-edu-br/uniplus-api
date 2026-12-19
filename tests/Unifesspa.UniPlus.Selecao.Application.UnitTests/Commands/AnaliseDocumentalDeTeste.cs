namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class AnaliseDocumentalDeTeste
{
    public static IReadOnlyList<MotivoEscolhidoComOrigem> Declarar(ProcessoSeletivo processo, bool incluirProcedimento = false)
    {
        FaseCronograma fase = processo.CronogramaFases[0];
        RegraRecursoFase? regra = incluirProcedimento ? ComProcedimento(fase.RegraRecurso!) : null;
        FaseCronograma alterada = FaseComTiposDeDecisaoBuilder.Reconstituir(fase,
            [.. fase.TiposDeDecisao.Select(static tipo => tipo.Codigo()), TipoMotivoDeDecisao.AnaliseDocumental.Codigo()], regra);
        processo.DefinirCronogramaFases([alterada], [], new([])).IsSuccess.Should().BeTrue();
        return MotivosDeDecisaoDoProcessoDeTeste.Escolha(processo);
    }

    private static RegraRecursoFase ComProcedimento(RegraRecursoFase recurso)
    {
        return RegraRecursoFase.Criar(recurso.Regra,
            ParametrosDoRecursoDeTeste.Declarados() with { FormularioCodigo = HomologacaoDasInscricoesDeTeste.FormularioDoRecurso },
            recurso.ProdutoAncoraId, ProcedimentosDeRecurso.De([
                .. recurso.Procedimentos.Itens,
                ProcedimentoDeRecursoDeclarado.De(TipoMotivoDeDecisao.AnaliseDocumental, null, RegrasDoCatalogoDeTeste.Recorrecao.Referencia()),
            ])).Value!;
    }

    public static CenarioDeRetificacaoPublicada Publicar(ProcessoSeletivo processo)
    {
        Declarar(processo, incluirProcedimento: true);
        return CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, PublicacaoDeTeste.Publicar(processo));
    }
}
