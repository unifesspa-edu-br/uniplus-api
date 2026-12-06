namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;

using static CasosDeCitacaoDosFormularios;

public sealed class DoFormularioTests
{
    [Theory]
    [InlineData("POSTERIOR")]
    [InlineData("OBRIGATORIO")]
    public void DoFormulario_SemFaseComDadoConhecido_Aceita(string dado)
    {
        ColetaDoFormulario coleta = Coleta(Item("CAMPO", 1, dado));
        ConhecimentoDosDados conhecimento = Conhecimento(coleta, Outro("OUTRO", true, "OBRIGATORIO"));
        ConferenciaDasRegrasDosFormularios.DoFormulario(conhecimento, Formulario(), MomentoDaConferencia.GravacaoDosItens, Posicoes("CAMPO"))
            .Should().BeEmpty();
    }

    [Theory]
    [InlineData("FACULTATIVO", GrafoFormularioErrorCodes.CitaDadoNaoConhecido)]
    [InlineData("DECLARADO", GrafoFormularioErrorCodes.CitaDadoNaoConhecido)]
    [InlineData("AUSENTE", GrafoFormularioErrorCodes.CitaDadoNaoConhecido)]
    [InlineData("DERIVADO", GrafoFormularioErrorCodes.CitaDadoNaoConhecido)]
    [InlineData("INTEGRACAO", GrafoFormularioErrorCodes.CitaDadoDeIntegracao)]
    public void DoFormulario_SemFaseComDadoInvalido_Recusa(string dado, string codigo)
    {
        ColetaDoFormulario coleta = Coleta(Item("CAMPO", 1, dado));
        ConhecimentoDosDados conhecimento = Conhecimento(coleta, Outro("OUTRO", false, "FACULTATIVO"));
        FieldError recusa = ConferenciaDasRegrasDosFormularios.DoFormulario(conhecimento, Formulario(), MomentoDaConferencia.GravacaoDosItens, Posicoes("CAMPO")).Single();
        recusa.Error.Code.Should().Be(codigo);
        recusa.Error.Message.Should().Be(dado == "INTEGRACAO" ? "A regra cita dado de integração externa, que não vale em regra de formulário." : "A regra cita dado que não é conhecido no formulário.");
        recusa.Field.Should().Be("itens[0].exibicao[0][0].codigoDoDado");
    }

    [Fact]
    public void DoFormulario_OrdemEnviadaDiferente_AcumulaNaOrdemDeclarada()
    {
        ColetaDoFormulario coleta = Coleta(Item("A", 1, "AUSENTE"), Item("B", 2, "INTEGRACAO"));
        IReadOnlyList<FieldError> recusas = ConferenciaDasRegrasDosFormularios.DoFormulario(Conhecimento(coleta), Formulario(), MomentoDaConferencia.GravacaoDosItens, Posicoes("B", "A"));
        recusas.Select(r => r.Field).Should().Equal("itens[1].exibicao[0][0].codigoDoDado", "itens[0].exibicao[0][0].codigoDoDado");
        recusas.Select(r => r.Error.Code).Should().Equal(GrafoFormularioErrorCodes.CitaDadoNaoConhecido, GrafoFormularioErrorCodes.CitaDadoDeIntegracao);
        recusas[0].Error.Message.Should().Be("A regra cita dado que não é conhecido no formulário.");
    }

    [Fact]
    public void DoFormulario_ParteNaoEnviada_RecusaSemCampoComIdentificacao()
    {
        ColetaDoFormulario coleta = Coleta(Item("A", 1, "AUSENTE"));
        FieldError recusa = ConferenciaDasRegrasDosFormularios.DoFormulario(Conhecimento(coleta), Formulario(), MomentoDaConferencia.GravacaoDosItens, Posicoes()).Single();
        recusa.Field.Should().BeNull();
        recusa.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
        recusa.Error.Message.Should().Be("A regra cita dado que não é conhecido no formulário. Formulário: INSCRICAO; regra: itens[0].");
    }

    [Fact]
    public void DoFormulario_CampoPosteriorECiclo_RecusaAmbos()
    {
        ColetaDoFormulario coleta = Coleta(Item("A", 1, "B"), Item("B", 2, "A"));
        IReadOnlyList<FieldError> recusas = ConferenciaDasRegrasDosFormularios.DoFormulario(Conhecimento(coleta), Formulario(), MomentoDaConferencia.GravacaoDosItens, Posicoes("A", "B"));
        recusas.Select(r => r.Error.Code).Should().Equal(GrafoFormularioErrorCodes.CitaDadoPosterior, GrafoFormularioErrorCodes.GrafoComCiclo);
        recusas[0].Error.Message.Should().Be("A regra cita dado que só é conhecido depois dela: numa fase posterior ou mais adiante no formulário.");
        recusas[0].Field.Should().Be("itens[0].exibicao[0][0].codigoDoDado");
        recusas[1].Error.Message.Should().Be("As regras dos campos do formulário formam um ciclo: A → B → A.");
        recusas[1].Field.Should().BeNull();
    }
    [Fact]
    public void DoFormulario_DadoAnteriorDoMesmoFormulario_Aceita()
    {
        ColetaDoFormulario coleta = Coleta(Item("A", 1), Item("B", 2, "A"));
        ConferenciaDasRegrasDosFormularios.DoFormulario(Conhecimento(coleta), Formulario(), MomentoDaConferencia.GravacaoDosItens, Posicoes("B", "A"))
            .Should().BeEmpty();
    }

    [Fact]
    public void Conferir_FaseDefinidaDepoisDaGravacao_RecusaDadoDeFasePosterior()
    {
        FaseCronograma inscricao = FaseDeTeste.Criar(1, "INSCRICAO", coletaInscricao: true);
        FaseCronograma habilitacao = FaseDeTeste.Criar(3, "HABILITACAO", organizadaEmChamadas: false);
        ColetaDoFormulario coleta = Coleta(Item("CAMPO", 1, "POSTERIOR"));
        ConhecimentoDosDados semFase = Conhecimento(coleta);
        ConferenciaDasRegrasDosFormularios.DoFormulario(semFase, Formulario(), MomentoDaConferencia.GravacaoDosItens, Posicoes("CAMPO")).Should().BeEmpty();
        ColetaDoFormulario comFase = coleta with { Formulario = coleta.Formulario with { FaseId = inscricao.Id } };
        ConhecimentoDosDados publicado = semFase with { Coletas = [comFase], Cronograma = [inscricao, habilitacao] };
        FieldError recusa = ConferenciaDasRegrasDosFormularios.Conferir(publicado).Single();
        recusa.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoPosterior);
        recusa.Field.Should().Be("formularios[0].itens[0].exibicao[0][0].codigoDoDado");
    }

    [Fact]
    public void DoFormulario_CampoDeGrupoCitadoForaDoGrupo_Recusa()
    {
        ColetaDoFormulario coleta = Coleta(Item("A", 2, "RENDA")) with
        { Grupos = [new GrupoDoGrafo("FAMILIA", 1, null, [], [Item("RENDA", 0)])] };
        FieldError recusa = ConferenciaDasRegrasDosFormularios.DoFormulario(Conhecimento(coleta), Formulario(), MomentoDaConferencia.GravacaoDosItens, Posicoes("A")).Single();
        recusa.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoDeMembroForaDoGrupo);
        recusa.Error.Message.Should().Be("A regra cita campo de grupo repetível fora do próprio grupo.");
        recusa.Field.Should().Be("itens[0].exibicao[0][0].codigoDoDado");
    }

    [Fact]
    public void DoFormulario_DerivadoComRespostaAnterior_Aceita()
    {
        ColetaDoFormulario coleta = Coleta(Item("DATA_NASCIMENTO", 1), Item("CAMPO", 2, "FAIXA_ETARIA"));
        CatalogoDosDadosCitados catalogo = new(new Dictionary<string, string>(), [],
            new Dictionary<string, IReadOnlyCollection<string>> { ["FAIXA_ETARIA"] = ["DATA_NASCIMENTO"] });
        ConhecimentoDosDados conhecimento = Conhecimento(coleta) with { Catalogo = catalogo };
        ConferenciaDasRegrasDosFormularios.DoFormulario(conhecimento, Formulario(), MomentoDaConferencia.GravacaoDosItens, Posicoes("CAMPO", "DATA_NASCIMENTO"))
            .Should().BeEmpty();
    }

    [Fact]
    public void DoFormulario_ResumoDeGrupoAnterior_Aceita()
    {
        ColetaDoFormulario coleta = Coleta(Item("CAMPO", 2, "TOTAL")) with
        { Grupos = [new GrupoDoGrafo("FAMILIA", 1, null, [], [Item("RENDA", 0)])] };
        CatalogoDosDadosCitados catalogo = new(new Dictionary<string, string>(), [],
            new Dictionary<string, IReadOnlyCollection<string>> { ["TOTAL"] = ["RENDA"] });
        ConhecimentoDosDados conhecimento = Conhecimento(coleta) with { Catalogo = catalogo };
        ConferenciaDasRegrasDosFormularios.DoFormulario(conhecimento, Formulario(), MomentoDaConferencia.GravacaoDosItens, Posicoes("CAMPO")).Should().BeEmpty();
    }

    [Fact]
    public void DoFormulario_SegundaOpcaoComUmaOpcaoDeCurso_Recusa()
    {
        ColetaDoFormulario coleta = Coleta(Item("CAMPO", 1, "MODALIDADE_SEGUNDA_OPCAO"));
        CatalogoDosDadosCitados catalogo = new(new Dictionary<string, string> { ["MODALIDADE_SEGUNDA_OPCAO"] = "INSCRICAO" }, [],
            new Dictionary<string, IReadOnlyCollection<string>>());
        ConhecimentoDosDados conhecimento = Conhecimento(coleta) with { Catalogo = catalogo, NumeroDeOpcoesDeCurso = 1 };
        FieldError recusa = ConferenciaDasRegrasDosFormularios.DoFormulario(conhecimento, Formulario(), MomentoDaConferencia.GravacaoDosItens, Posicoes("CAMPO")).Single();
        recusa.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
        recusa.Error.Message.Should().Be("A regra cita dado que não é conhecido no formulário.");
        recusa.Field.Should().Be("itens[0].exibicao[0][0].codigoDoDado");
    }

    [Theory]
    [InlineData("RENDA_PER_CAPITA")]
    [InlineData("FAIXA_DE_RENDA")]
    public void DoFormulario_DerivadoSemRespostaNecessaria_Recusa(string dado)
    {
        ColetaDoFormulario coleta = Coleta(Item("CAMPO", 1, dado));
        CatalogoDosDadosCitados catalogo = new(new Dictionary<string, string>(), [],
            new Dictionary<string, IReadOnlyCollection<string>> { ["RENDA_PER_CAPITA"] = ["RENDA"], ["FAIXA_DE_RENDA"] = ["RENDA_PER_CAPITA"] });
        ConhecimentoDosDados conhecimento = Conhecimento(coleta) with { Catalogo = catalogo };
        FieldError recusa = ConferenciaDasRegrasDosFormularios.DoFormulario(conhecimento, Formulario(), MomentoDaConferencia.GravacaoDosItens, Posicoes("CAMPO")).Single();
        recusa.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
        recusa.Error.Message.Should().Be("A regra cita dado que não é conhecido no formulário.");
        recusa.Field.Should().Be("itens[0].exibicao[0][0].codigoDoDado");
    }

    [Fact]
    public void DoFormulario_FaseForaDoCronograma_ConfereOrigemSemRecusarFase()
    {
        ColetaDoFormulario coleta = Coleta(Item("A", 1, "POSTERIOR"), Item("B", 2, "AUSENTE"));
        coleta = coleta with { Formulario = coleta.Formulario with { FaseId = Guid.Parse("42d00da0-6a67-4e6d-9c35-7f00738dcd99") } };
        IReadOnlyList<FieldError> recusas = ConferenciaDasRegrasDosFormularios.DoFormulario(
            Conhecimento(coleta), Formulario(), MomentoDaConferencia.GravacaoDosItens, Posicoes("A", "B"));
        recusas.Select(r => r.Origem).Should().Equal("AUSENTE");
        recusas[0].Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Fact]
    public void DoFormulario_FasePresenteComDadoPosterior_Recusa()
    {
        FaseCronograma inscricao = FaseDeTeste.Criar(1, "INSCRICAO", coletaInscricao: true);
        FaseCronograma habilitacao = FaseDeTeste.Criar(3, "HABILITACAO", organizadaEmChamadas: false);
        ColetaDoFormulario coleta = Coleta(Item("CAMPO", 1, "POSTERIOR"));
        coleta = coleta with { Formulario = coleta.Formulario with { FaseId = inscricao.Id } };
        ConhecimentoDosDados conhecimento = Conhecimento(coleta) with { Cronograma = [inscricao, habilitacao] };
        FieldError recusa = ConferenciaDasRegrasDosFormularios.DoFormulario(conhecimento, Formulario(), MomentoDaConferencia.GravacaoDosItens, Posicoes("CAMPO")).Single();
        recusa.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoPosterior);
        recusa.Error.Message.Should().Be("A regra cita dado que só é conhecido depois dela: numa fase posterior ou mais adiante no formulário.");
        recusa.Field.Should().Be("itens[0].exibicao[0][0].codigoDoDado");
    }

}
