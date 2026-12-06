namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Desempate;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Desempate;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDoDesempatePorAreaEnem;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ClassificacaoDoDocumentoDeTeste;

public sealed class RecusasDosCriteriosDesempateTests
{
    [Fact]
    public void Recusas_AreaRepetidaEForaDoQuadro_MantemAsDuasCausas()
    {
        ConfiguracaoDeclarada configuracao = ComCriterios(ClassificacaoEnem(), PorArea(1, "FISICA"), PorArea(2, "FISICA"));
        IReadOnlyList<FieldError> recusas = PendenciasDoDesempate.RecusasDosCriteriosDesempate(configuracao);

        recusas.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("classificacao.criterios[1].parametros.areas[0]", DesempatePorAreaEnemErrorCodes.AreaCitadaPorOutroCriterio),
            ("classificacao.criterios[0].parametros.areas[0]", DesempatePorAreaEnemErrorCodes.ForaDoQuadro),
            ("classificacao.criterios[1].parametros.areas[0]", DesempatePorAreaEnemErrorCodes.ForaDoQuadro));
        recusas[0].Error.Message.Should().NotContain("Áreas aceitas:");
        recusas[1].Error.Message.Should().Contain("Áreas aceitas:");
        recusas[2].Error.Message.Should().NotContain("Áreas aceitas:");
    }

    [Fact]
    public void Recusas_DuasAreasForaDoQuadro_DevolveCadaCampo()
    {
        ConfiguracaoDeclarada configuracao = ComCriterios(ClassificacaoEnem(), PorArea(1, "FISICA"), PorArea(2, "QUIMICA"));

        PendenciasDoDesempate.RecusasDosCriteriosDesempate(configuracao).Select(static recusa => (recusa.Field, recusa.Error.Code))
            .Should().Equal(
                ("classificacao.criterios[0].parametros.areas[0]", DesempatePorAreaEnemErrorCodes.ForaDoQuadro),
                ("classificacao.criterios[1].parametros.areas[0]", DesempatePorAreaEnemErrorCodes.ForaDoQuadro));
    }

    [Fact]
    public void Recusas_DoisCriteriosSemQuadro_DevolveCadaCampo()
    {
        ConfiguracaoDeclarada configuracao = ComCriterios(ClassificacaoImportadaSemEnem(), PorArea(1, "REDACAO"), PorArea(2, "MATEMATICA"));

        PendenciasDoDesempate.RecusasDosCriteriosDesempate(configuracao).Select(static recusa => (recusa.Field, recusa.Error.Code))
            .Should().Equal(
                ("classificacao.criterios[0].regra.codigo", DesempatePorAreaEnemErrorCodes.SemQuadro),
                ("classificacao.criterios[1].regra.codigo", DesempatePorAreaEnemErrorCodes.SemQuadro));
    }

    [Fact]
    public void Recusas_CriteriosForaDaOrdemNoDocumento_ApontamAsPosicoesEnviadas()
    {
        ConfiguracaoDeclarada configuracao = ComCriterios(ClassificacaoEnem(), PorArea(2, "FISICA"), PorArea(1, "REDACAO"));
        OrigemNoDocumento origem = OrigemNoDocumento.DasPosicoes(new Dictionary<string, IReadOnlyList<int>>
        {
            ["classificacao.criteriosDeDesempate"] = [1, 0],
        });

        PonteiroNoDocumento.Converter(PendenciasDoDesempate.RecusasDosCriteriosDesempate(configuracao), origem)
            .Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
                ("/classificacao/criteriosDeDesempate/0/parametros/areas/0", DesempatePorAreaEnemErrorCodes.ForaDoQuadro));
    }

    [Fact]
    public void Recusas_DocumentoComCriterioRecusadoNaLeitura_ApontamAPosicaoEnviada()
    {
        CriterioDeDesempateNoDocumento[] documento =
        [
            new(0, new(RegraDigitada, "v1"), new(null, null, [])),
            new(1, Referencia(RegraDeDesempate.MaiorNotaPorAreaDoEnem), new(null, null, ["FISICA"])),
        ];
        ItensLidosDaClassificacao<CriterioDesempate> lidos = LeituraDosCriteriosDeDesempate.Ler(documento, Etapas(), Cadastros());
        ConfiguracaoDeclarada configuracao = ComCriterios(ClassificacaoEnem(), [.. lidos.Itens.Select(static item => item.Item)]);

        PonteiroNoDocumento.Converter(PendenciasDoDesempate.RecusasDosCriteriosDesempate(configuracao), lidos.Origem(LeituraDosCriteriosDeDesempate.Lista))
            .Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
                ("/classificacao/criteriosDeDesempate/1/parametros/areas/0", DesempatePorAreaEnemErrorCodes.ForaDoQuadro));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Recusas_EstadosDoDesempate_ConcordamComPainel(int estado)
    {
        ConfiguracaoDeclarada configuracao = estado switch
        {
            0 => ComCriterios(ClassificacaoEnem(), PorArea(1, "REDACAO")),
            1 => ComCriterios(ClassificacaoEnem(), PorArea(1, "FISICA"), PorArea(2, "FISICA")),
            _ => ComCriterios(ClassificacaoImportadaSemEnem(), PorArea(1, "REDACAO"), PorArea(2, "REDACAO")),
        };
        IReadOnlyList<FieldError> recusas = PendenciasDoDesempate.RecusasDosCriteriosDesempate(configuracao);
        IReadOnlyList<ItemConformidade> painel = ItensDoDesempate.Avaliar(configuracao);

        ConferirParidade(painel, recusas, "desempate_area_enem_citada_por_dois_criterios", DesempatePorAreaEnemErrorCodes.AreaCitadaPorOutroCriterio);
        ConferirParidade(painel, recusas, "desempate_area_enem_fora_do_quadro", DesempatePorAreaEnemErrorCodes.ForaDoQuadro);
        ConferirParidade(painel, recusas, "desempate_area_enem_sem_quadro", DesempatePorAreaEnemErrorCodes.SemQuadro);
        if (estado == 0) recusas.Should().BeEmpty();
    }

    private static void ConferirParidade(IReadOnlyList<ItemConformidade> painel, IReadOnlyList<FieldError> recusas, string item, string codigo) =>
        painel.Single(entrada => entrada.Codigo == item).Ok.Should().Be(!recusas.Any(recusa => recusa.Error.Code == codigo));

    private static ConfiguracaoDeclarada ComCriterios(ConfiguracaoClassificacao classificacao, params CriterioDesempate[] criterios)
    {
        ConfiguracaoDeclarada raiz = ProcessoConformeFactory.Criar().Declaracao();
        return new ConfiguracaoDeclarada(
            raiz.Identidade, raiz.Cronograma, new AvaliacaoDeclarada(raiz.Avaliacao.Etapas, criterios, classificacao),
            raiz.Vagas, raiz.Exigencias, raiz.Coleta, raiz.DivulgacaoETaxa);
    }
}
