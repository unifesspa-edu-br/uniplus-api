namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ColetaLidaDeTeste;

/// <summary>
/// Os formulários, os dados, os grupos, os termos, as opções e os cálculos do documento viram a coleta declarada, cada parte com o código
/// que a identifica e a posição em que foi enviada, e o dado que o catálogo não tem é recusado no campo que o cita.
/// </summary>
public sealed class LeituraDaColetaTests
{
    [Fact(DisplayName = "Os dados, o grupo, o termo e o formulário que os usa viram declarações, cada uma com o código e a posição enviada")]
    public void Coleta_Completa_ViraDeclaracoes()
    {
        ColetaLida lida = Ler(CadastrosComTermo(), FormularioCompleto());

        lida.Coleta.Formularios.Select(static f => f.Codigo.Valor).Should().Equal(Formulario);
        lida.Coleta.Campos.Select(static campo => campo.DadoCodigo).Should().Equal(Renda, Escolaridade, RendaDoMembro);
        lida.Coleta.Itens.Select(static campo => campo.DadoCodigo).Should().Equal(Renda, Escolaridade);
        lida.Coleta.GruposColetados.Select(static grupo => grupo.Codigo).Should().Equal("FAMILIARES");
        lida.Coleta.TermosExigidos.Select(static termo => termo.Codigo).Should().Equal("VERACIDADE");
        lida.Coleta.OpcoesDeclaradas.Select(static opcao => opcao.Codigo).Should().Equal("MEDIO", "SUPERIOR");
        new[] { Renda, Escolaridade, RendaDoMembro }.Should().NotContain(dado => lida.Origem.DadoEnviadoSemAdocao(dado));
        lida.Origem.GrupoEnviadoSemAdocao("FAMILIARES").Should().BeFalse();
        lida.Origem.FormularioPodeTerFicadoDeFora(Formulario).Should().BeFalse();
        Causas(lida).Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Coleta_GrupoOuFormularioRecusado_NaoTrazOsCamposDoGrupo(bool soOGrupo)
    {
        FormularioNoDocumento formulario = FormularioCompleto();
        ColetaLida lida = Ler(CadastrosComTermo(), soOGrupo
            ? formulario with { Grupos = [formulario.Grupos[0] with { Minimo = "ilegível" }] }
            : formulario with { FaseChave = "fase_inexistente" });

        Causas(lida).Should().NotBeEmpty();
        lida.Coleta.GruposColetados.Should().BeEmpty();
        lida.Coleta.Campos.Should().NotContain(static campo => campo.DadoCodigo == RendaDoMembro);
    }

    [Fact]
    public void Coleta_FormularioComPrazo_ConservaDeclaracao()
    {
        JanelaDeTempo prazo = new(new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), null);
        ColetaLida lida = Ler(DoFormulario(0) with { PrazoDeEnvio = prazo });
        lida.Coleta.Formularios.Should().ContainSingle().Which.PrazoDeEnvio.Should().Be(prazo);
    }

    private static FormularioNoDocumento FormularioCompleto() =>
        DoFormulario(0)
            .ComItens(Item(0, Renda, 1), Item(1, Escolaridade, 2).ComOpcoes(new(0, "MEDIO", "Ensino médio"), new(1, "SUPERIOR", "Ensino superior")))
            .ComGrupos(Grupo(0, "FAMILIARES", 3, Item(0, RendaDoMembro, 1)))
            .ComTermos(TermoExigido(0, "VERACIDADE", "TERMO_VERACIDADE", 1));

    private static CadastrosCitadosNoDocumento CadastrosComTermo() =>
        new(DocumentoLidoDeTeste.LidoEm)
        {
            Catalogo = new()
            {
                DadosDoCandidato = CadastrosDaColeta().Catalogo.DadosDoCandidato,
                VersoesDeTermo = new Dictionary<(string, int), VersaoTermoEscolhida> { [("TERMO_VERACIDADE", 1)] = Termo("TERMO_VERACIDADE", 1) },
            },
        };

    [Fact(DisplayName = "O formulário recusado antes não desloca a posição de origem: a origem da lista acha a posição enviada")]
    public void FormularioRecusado_ConservaAPosicaoDeOrigemDosSeguintes()
    {
        ColetaLida lida = Ler(DoFormulario(0, codigo: null), DoFormulario(1, "SEGUNDO").ComItens(Item(0, Renda, 1)));

        lida.Coleta.Formularios.Select(static f => f.Codigo.Valor).Should().Equal("SEGUNDO");
        lida.Origem.PosicaoDeOrigem("formularios", 0).Should().Be(1);
    }

    [Fact(DisplayName = "A derivação cita o dado pelo código, e a ordem de avaliação das regras é a posição delas na lista")]
    public void Derivacao_CitaODadoPeloCodigo()
    {
        ColetaLida lida = LerCalculos(Calculo(0, BaixaRenda, Quando(0, Renda, 1500m), Quando(1, Renda, 3000m)));

        ConfiguracaoDerivacaoDado derivacao = lida.Coleta.RegrasDerivacao.Should().ContainSingle().Subject;
        derivacao.CodigoDado.Should().Be(BaixaRenda);
        derivacao.Regras.OrderBy(static regra => regra.Ordem).Select(static regra => regra.Ordem).Should().Equal(0, 1);
        derivacao.Regras.SelectMany(static regra => regra.Condicoes).Select(static condicao => condicao.Dado).Should().OnlyContain(dado => dado == Renda);
        Causas(lida).Should().BeEmpty();
    }

    [Fact(DisplayName = "A derivação que cita um dado sem declaração no catálogo é recusada no campo que o cita, sem repetir o código escrito")]
    public void Derivacao_QueCitaDadoInexistente_ERecusadaNoCampoQueCita()
    {
        ColetaLida lida = LerCalculos(Calculo(0, BaixaRenda, Quando(0, "DADO_QUE_NAO_EXISTE", 1500m)));

        lida.Coleta.RegrasDerivacao.Should().BeEmpty();
        Causas(lida).Should().Equal(("/coleta/calculosDosDados/0/regras/0/quando/0/0/codigoDoDado", PredicadoDnfErrorCodes.DadoDesconhecido));
        lida.Origem.PartesRecusadas.Select(static parte => parte.Causa.Error.Message).Should().NotContain(mensagem => mensagem.Contains("NAO_EXISTE", StringComparison.Ordinal));
        lida.Origem.DadoEnviadoSemAdocao(BaixaRenda).Should().BeTrue();
    }

    [Fact(DisplayName = "A opção de código repetido no mesmo dado é recusada na segunda ocorrência, e a primeira vale")]
    public void Opcao_DeCodigoRepetido_ERecusadaNaSegunda()
    {
        FormularioNoDocumento formulario = DoFormulario(0)
            .ComItens(Item(0, Escolaridade, 1).ComOpcoes(new(0, "MEDIO", "Ensino médio"), new(1, "MEDIO", "Ensino médio de novo"), new(2, "SUPERIOR", "Ensino superior")));

        ColetaLida lida = Ler(formulario);

        lida.Coleta.OpcoesDeclaradas.Select(static opcao => opcao.Rotulo).Should().Equal("Ensino médio", "Ensino superior");
        Causas(lida).Should().Equal(("/formularios/0/itens/0/opcoes/1/codigo", OpcoesDoDadoErrorCodes.CodigoRepetido));
        lida.Coleta.Campos.Should().ContainSingle();
    }

    [Fact(DisplayName = "O código de dado repetido entre dois itens do formulário é recusado no segundo, no campo do dado")]
    public void Dado_Repetido_ERecusadoNoSegundo()
    {
        ColetaLida lida = Ler(DoFormulario(0).ComItens(Item(0, Renda, 1), Item(1, Renda, 2)));

        lida.Coleta.Campos.Select(static campo => campo.DadoCodigo).Should().Equal(Renda);
        Causas(lida).Should().Equal(("/formularios/0/itens/1/codigoDoDado", GrafoFormularioErrorCodes.DadoDuplicado));
    }
}
