namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;

using static CasosDeCitacaoDosFormularios;

public sealed class FasesDasCitacoesTests
{
    [Theory]
    [InlineData("MODALIDADE_CONVOCACAO")]
    [InlineData("DERIVADO")]
    public void DoFormulario_FaseDoDadoForaDoCronograma_AdiaARecusa(string dado)
    {
        FaseCronograma inscricao = FaseDeTeste.Criar(1, "INSCRICAO", coletaInscricao: true);
        ColetaDoFormulario coleta = Coleta(Item("CAMPO", 1, dado));
        coleta = coleta with { Formulario = coleta.Formulario with { FaseId = inscricao.Id } };
        CatalogoDosDadosCitados catalogo = new(new Dictionary<string, string> { ["MODALIDADE_CONVOCACAO"] = "HABILITACAO" }, [],
            new Dictionary<string, IReadOnlyCollection<string>> { ["DERIVADO"] = ["MODALIDADE_CONVOCACAO"] });
        ConhecimentoDosDados conhecimento = Conhecimento(coleta) with { Cronograma = [inscricao], Catalogo = catalogo };
        ConferenciaDasRegrasDosFormularios.DoFormulario(conhecimento, Formulario(), MomentoDaConferencia.GravacaoDosItens, Posicoes("CAMPO")).Should().BeEmpty();
        FieldError recusa = ConferenciaDasRegrasDosFormularios.Conferir(conhecimento).Single();
        recusa.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
        recusa.Error.Message.Should().Be("A regra cita dado que não é conhecido no formulário.");
        recusa.Field.Should().Be("formularios[0].itens[0].exibicao[0][0].codigoDoDado");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Conferir_DerivadoComDependenciaPosterior_RecusaComCaminho(bool publicacao)
    {
        FaseCronograma inscricao = FaseDeTeste.Criar(1, "INSCRICAO", coletaInscricao: true);
        FaseCronograma habilitacao = FaseDeTeste.Criar(3, "HABILITACAO", organizadaEmChamadas: false);
        ColetaDoFormulario coleta = Coleta(Item("CAMPO", 1, "DERIVADO"));
        coleta = coleta with { Formulario = coleta.Formulario with { FaseId = inscricao.Id } };
        CatalogoDosDadosCitados catalogo = new(new Dictionary<string, string> { ["MODALIDADE_CONVOCACAO"] = "HABILITACAO" }, [],
            new Dictionary<string, IReadOnlyCollection<string>> { ["DERIVADO"] = ["MODALIDADE_CONVOCACAO"] });
        ConhecimentoDosDados conhecimento = Conhecimento(coleta) with { Cronograma = [inscricao, habilitacao], Catalogo = catalogo };
        IReadOnlyList<FieldError> recusas = publicacao ? ConferenciaDasRegrasDosFormularios.Conferir(conhecimento)
            : ConferenciaDasRegrasDosFormularios.DoFormulario(conhecimento, Formulario(), MomentoDaConferencia.GravacaoDosItens, Posicoes("CAMPO"));
        FieldError recusa = recusas.Should().ContainSingle().Subject;
        recusa.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoPosterior);
        recusa.Field.Should().Be(publicacao ? "formularios[0].itens[0].exibicao[0][0].codigoDoDado" : "itens[0].regras.exibicao[0][0].dado");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DoFormulario_ModalidadeDaConvocacao_ConfereFase(bool naHabilitacao)
    {
        FaseCronograma inscricao = FaseDeTeste.Criar(1, "INSCRICAO", coletaInscricao: true);
        FaseCronograma habilitacao = FaseDeTeste.Criar(3, "HABILITACAO", organizadaEmChamadas: false);
        ColetaDoFormulario coleta = Coleta(Item("CAMPO", 1, "MODALIDADE_CONVOCACAO"));
        coleta = coleta with { Formulario = coleta.Formulario with { FaseId = naHabilitacao ? habilitacao.Id : inscricao.Id } };
        CatalogoDosDadosCitados catalogo = new(new Dictionary<string, string> { ["MODALIDADE_CONVOCACAO"] = "HABILITACAO" }, [], new Dictionary<string, IReadOnlyCollection<string>>());
        ConhecimentoDosDados conhecimento = Conhecimento(coleta) with { Cronograma = [inscricao, habilitacao], Catalogo = catalogo };
        IReadOnlyList<FieldError> recusas = ConferenciaDasRegrasDosFormularios.DoFormulario(conhecimento, Formulario(), MomentoDaConferencia.GravacaoDosItens, Posicoes("CAMPO"));
        if (naHabilitacao) { recusas.Should().BeEmpty(); return; }
        recusas.Should().ContainSingle();
        recusas[0].Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoPosterior);
        recusas[0].Error.Message.Should().Be("A regra cita dado que só é conhecido depois dela: numa fase posterior ou mais adiante no formulário.");
        recusas[0].Field.Should().Be("itens[0].regras.exibicao[0][0].dado");
    }
}
