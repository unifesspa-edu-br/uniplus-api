namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.FasesDoCronogramaDeTeste;

/// <summary>
/// A regra de recurso da fase: o <see cref="DefinirCronogramaFasesCommandHandler"/> confere a regra contra o
/// catálogo de regras e a âncora contra o catálogo de tipos de ato, e congela cada âncora no produto da sua
/// própria fase.
/// </summary>
public sealed class DefinirCronogramaFasesAncoraDoRecursoTests
{
    [Fact(DisplayName = "CA-02/D9: referenciar uma regra de OUTRO TipoRegra em RegraRecurso é recusado com RegraRecursoFase.RegraCatalogoInvalida")]
    public async Task Handle_RegraRecursoDeTipoIncompativel_Recusa()
    {
        CenarioDoCronogramaDeFases cenario = CenarioComTipoDaClassificacao(TipoAtoDaClassificacao()).ComRegraNoCatalogo(RegraDoFadaDeTeste());
        FaseCronogramaInput fase = cenario.CadastrarFase(FaseCanonicaDoResultadoFinal()) with
        {
            RegraRecurso = RecursoAncoradoNaClassificacao() with { RegraCodigo = RegraDoFadaDeTeste().Codigo },
        };

        Result resultado = await cenario.DefinirFasesAsync(fase);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("RegraRecursoFase.RegraCatalogoInvalida");
    }

    [Fact(DisplayName = "CA-18: âncora cujo tipo de ato CONGELA configuração é recusada com ProcessoSeletivo.TipoQueCongelaDeclaradoComoResultado")]
    public async Task Handle_AncoraEmAtoCongelante_Recusa()
    {
        CenarioDoCronogramaDeFases cenario = CenarioComTipoDaClassificacao(TipoAtoDaClassificacao() with { CongelaConfiguracao = true });
        FaseCronogramaInput fase = FaseRecorrivelAncorada(cenario, ProdutoDaClassificacao("PRELIMINAR"));

        Result resultado = await cenario.DefinirFasesAsync(fase);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.TipoQueCongelaDeclaradoComoResultado");
    }

    [Fact(DisplayName = "CA-08: âncora cujo tipo de ato tem efeito IRREVERSÍVEL é recusada com RegraRecursoFase.AncoraEmAtoIrreversivel")]
    public async Task Handle_AncoraEmAtoIrreversivel_Recusa()
    {
        CenarioDoCronogramaDeFases cenario = CenarioComTipoDaClassificacao(TipoAtoDaClassificacao() with { EfeitoIrreversivel = true });
        FaseCronogramaInput fase = FaseRecorrivelAncorada(cenario, ProdutoDaClassificacao("PRELIMINAR"));

        Result resultado = await cenario.DefinirFasesAsync(fase);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("RegraRecursoFase.AncoraEmAtoIrreversivel",
            "o ato que encerra a matéria não se desfaz, e o recurso cabível é contra o resultado que o fundamenta");
    }

    [Fact(DisplayName = "A regra fora do catálogo, o ato irreversível e o prazo recusado do recurso da fase saem juntos, na ordem dos campos")]
    public async Task Handle_RegraAtoEPrazoRecusados_SaemJuntosNaOrdem()
    {
        CenarioDoCronogramaDeFases cenario = CenarioComTipoDaClassificacao(TipoAtoDaClassificacao() with { EfeitoIrreversivel = true })
            .ComRegraNoCatalogo(RegraDoFadaDeTeste());
        FaseCronogramaInput ancorada = FaseRecorrivelAncorada(cenario, ProdutoDaClassificacao("PRELIMINAR"));
        FaseCronogramaInput fase = ancorada with
        {
            RegraRecurso = ancorada.RegraRecurso! with { RegraCodigo = RegraDoFadaDeTeste().Codigo, PrazoValor = 0m },
        };

        Result resultado = await cenario.DefinirFasesAsync(fase);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("fases[0].regraRecurso.regraCodigo", "RegraRecursoFase.RegraCatalogoInvalida"),
            ("fases[0].regraRecurso.atoAncoraCodigo", "RegraRecursoFase.AncoraEmAtoIrreversivel"),
            ("fases[0].regraRecurso.prazoValor", "RegraRecursoFase.PrazoNaoPositivo"));
    }

    [Fact(DisplayName = "A regra fora do catálogo e o prazo recusado não escondem a falta do resultado preliminar de que o prazo corre")]
    public async Task Handle_RegraEPrazoRecusadosSemPreliminar_SaemTodasNaOrdem()
    {
        CenarioDoCronogramaDeFases cenario = CenarioComTipoDaClassificacao(TipoAtoDaClassificacao()).ComRegraNoCatalogo(RegraDoFadaDeTeste());
        FaseCronogramaInput ancorada = FaseRecorrivelAncorada(cenario, ProdutoDaClassificacao("DEFINITIVO"));
        FaseCronogramaInput fase = ancorada with
        {
            RegraRecurso = ancorada.RegraRecurso! with { RegraCodigo = RegraDoFadaDeTeste().Codigo, PrazoValor = 0m },
        };

        Result resultado = await cenario.DefinirFasesAsync(fase);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("fases[0].regraRecurso.regraCodigo", "RegraRecursoFase.RegraCatalogoInvalida"),
            ("fases[0].produtos", "RegraRecursoFase.FaseSemProdutoPreliminar"),
            ("fases[0].regraRecurso.prazoValor", "RegraRecursoFase.PrazoNaoPositivo"));
    }

    [Fact(DisplayName = "A regra fora do catálogo não esconde a publicação de referência que não é um resultado preliminar da fase")]
    public async Task Handle_RegraRecusadaComReferenciaForaDosPreliminares_SaemAsDuas()
    {
        CenarioDoCronogramaDeFases cenario = CenarioComTipoDaClassificacao(TipoAtoDaClassificacao()).ComRegraNoCatalogo(RegraDoFadaDeTeste());
        FaseCronogramaInput ancorada = FaseRecorrivelAncorada(cenario, ProdutoDaClassificacao("PRELIMINAR"));
        FaseCronogramaInput fase = ancorada with
        {
            RegraRecurso = ancorada.RegraRecurso! with { RegraCodigo = RegraDoFadaDeTeste().Codigo, AtoAncoraCodigo = "ATO-FORA" },
        };

        Result resultado = await cenario.DefinirFasesAsync(fase);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("fases[0].regraRecurso.regraCodigo", "RegraRecursoFase.RegraCatalogoInvalida"),
            ("fases[0].regraRecurso.atoAncoraCodigo", "RegraRecursoFase.AncoraNaoEhProdutoPreliminarDaFase"));
    }

    [Fact(DisplayName = "A falta do resultado preliminar de que o prazo corre sai uma vez só, embora a montagem da regra e a fase usem a mesma conferência")]
    public async Task Handle_SemPreliminarComRegraValida_RecusaUmaVezSo()
    {
        CenarioDoCronogramaDeFases cenario = CenarioComTipoDaClassificacao(TipoAtoDaClassificacao());

        Result resultado = await cenario.DefinirFasesAsync(FaseRecorrivelAncorada(cenario, ProdutoDaClassificacao("DEFINITIVO")));

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("fases[0].produtos", "RegraRecursoFase.FaseSemProdutoPreliminar"));
    }

    [Fact(DisplayName = "CA-08 (contraprova): âncora em ato reversível e não congelante é aceita")]
    public async Task Handle_AncoraEmAtoReversivel_Aceita()
    {
        CenarioDoCronogramaDeFases cenario = CenarioComTipoDaClassificacao(TipoAtoDaClassificacao());
        FaseCronogramaInput ancorada = FaseRecorrivelAncorada(cenario, ProdutosPreliminarEDefinitivo());
        FaseCronogramaInput fase = ancorada with { RegraRecurso = RecursoAncoradoNaClassificacao() with { AdmiteInstanciaSuperior = true, PrazoSegundaInstanciaValor = 3m, PrazoSegundaInstanciaUnidade = "DIAS_UTEIS" } };

        Result resultado = await cenario.DefinirFasesAsync(fase);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        cenario.Processo.CronogramaFases.Should().ContainSingle().Which.Produtos.Should().HaveCount(2);
        cenario.Processo.CronogramaFases.Single().RegraRecurso!.Parametros.AdmiteInstanciaSuperior.Should().BeTrue(
            "a declaração é da janela, e o handler a leva do payload, não a fixa");
    }

    // As duas primeiras fases publicam RESULTADO_CLASSIFICACAO e admitem recurso: a situação observada em
    // homologação, em que o código do ato sozinho não diz de qual das duas publicações o prazo do candidato conta.
    [Fact(DisplayName = "CA-01: duas fases que publicam o MESMO tipo de ato ancoram cada uma no produto da sua própria fase")]
    public async Task Handle_DuasFasesComOMesmoAtoAncora_ResolveCadaAncoraNaPropriaFase()
    {
        CenarioDoCronogramaDeFases cenario = CenarioComTipoDaClassificacao(TipoAtoDaClassificacao());
        FaseCronogramaInput biopsicossocial = FaseDeRecursoSobAClassificacao(cenario, FaseCanonicaRecorrivel() with { Codigo = "AVALIACAO_BIOPSICOSSOCIAL" }, ordem: 1);
        FaseCronogramaInput preliminar = FaseDeRecursoSobAClassificacao(cenario, FaseCanonicaRecorrivel(), ordem: 2);
        FaseCronogramaInput conclusiva = cenario.CadastrarFase(FaseCanonicaDoResultadoFinal()) with { Ordem = 3 };

        Result resultado = await cenario.DefinirFasesAsync(biopsicossocial, preliminar, conclusiva);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        CadaRegraAncoraNoProdutoDaPropriaFase(cenario.Processo);
    }

    private static CenarioDoCronogramaDeFases CenarioComTipoDaClassificacao(TipoAtoPublicadoView tipo) =>
        CenarioDoCronogramaDeFases.EmRascunho().ComTipoDeAto(tipo).ComRegraNoCatalogo(RegraDePrazoDeRecurso());

    private static FaseCronogramaInput FaseRecorrivelAncorada(CenarioDoCronogramaDeFases cenario, params ProdutoDaFaseInput[] produtos) =>
        cenario.CadastrarFase(FaseCanonicaRecorrivel()) with
        {
            Produtos = produtos,
            RegraRecurso = RecursoAncoradoNaClassificacao(),
        };

    private static FaseCronogramaInput FaseDeRecursoSobAClassificacao(CenarioDoCronogramaDeFases cenario, FaseCanonicaView faseCanonica, int ordem) =>
        cenario.CadastrarFase(faseCanonica) with
        {
            Ordem = ordem,
            Produtos = [ProdutoDaClassificacao("PRELIMINAR")],
            RegraRecurso = RecursoAncoradoNaClassificacao(),
        };

    private static void CadaRegraAncoraNoProdutoDaPropriaFase(ProcessoSeletivo processo)
    {
        FaseCronograma[] recorriveis = [.. processo.CronogramaFases.Where(f => f.RegraRecurso is not null).OrderBy(f => f.Ordem)];
        recorriveis.Should().HaveCount(2);
        foreach (FaseCronograma fase in recorriveis)
        {
            fase.RegraRecurso!.ProdutoAncoraId.Should().Be(fase.Produtos.Single().Id,
                "cada regra resolve para o produto da SUA fase, e nenhuma para a publicação da outra");
        }

        recorriveis[0].RegraRecurso!.ProdutoAncoraId.Should().NotBe(recorriveis[1].RegraRecurso!.ProdutoAncoraId);
    }
}
