namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Desempate;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Desempate;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDoDesempatePorAreaEnem;

public sealed class ConversaoDasViolacoesDoDesempateTests
{
    [Fact]
    public void Recusas_AreaRepetidaEForaDoQuadro_GravacaoEPublicacaoConcordam()
    {
        CriterioDesempate[] criterios = [PorArea(1, "FISICA"), PorArea(2, "FISICA")];
        ConfiguracaoDeclarada configuracao = ComCriterios(criterios);
        Result gravacao = RegrasDoDesempate.ConferirSubstituicao(configuracao, criterios);
        IReadOnlyList<FieldError> publicacao = PendenciasDoDesempate.RecusasDosCriteriosDesempate(configuracao);

        gravacao.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("criterios[0].parametros.areas[0]", DesempatePorAreaEnemErrorCodes.ForaDoQuadro),
            ("criterios[1].parametros.areas[0]", DesempatePorAreaEnemErrorCodes.ForaDoQuadro));
        publicacao.Select(static erro => (erro.Field, erro.Error.Code, erro.Error.Message)).Should().Equal(
            gravacao.Errors.Select(static erro => ((string?)$"classificacao.{erro.Field}", erro.Error.Code, erro.Error.Message)));
        publicacao[0].Error.Message.Should().Contain("Áreas aceitas:");
        publicacao[1].Error.Message.Should().NotContain("Áreas aceitas:");
    }

    [Fact]
    public void Painel_AreaRepetidaEForaDoQuadro_MostraAsDuasFalhas()
    {
        ConfiguracaoDeclarada configuracao = ComCriterios([PorArea(1, "FISICA"), PorArea(2, "FISICA")]);
        IReadOnlyList<ItemConformidade> painel = ItensDoDesempate.Avaliar(configuracao);
        painel.Single(static item => item.Codigo == "desempate_area_enem_citada_por_dois_criterios").Ok.Should().BeFalse();
        painel.Single(static item => item.Codigo == "desempate_area_enem_fora_do_quadro").Ok.Should().BeFalse();
    }

    private static ConfiguracaoDeclarada ComCriterios(CriterioDesempate[] criterios)
    {
        ConfiguracaoDeclarada raiz = ProcessoConformeFactory.Criar().Declaracao();
        return new ConfiguracaoDeclarada(
            raiz.Identidade, raiz.Cronograma, new AvaliacaoDeclarada(raiz.Avaliacao.Etapas, criterios, ClassificacaoEnem()),
            raiz.Vagas, raiz.Exigencias, raiz.Coleta, raiz.DivulgacaoETaxa);
    }
}
