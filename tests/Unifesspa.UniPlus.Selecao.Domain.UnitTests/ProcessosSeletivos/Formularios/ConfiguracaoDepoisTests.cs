namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ConfiguracaoDepoisTests
{
    [Fact]
    public void Depois_TrocaAsColecoes_AplicaSaidasEEntradas()
    {
        FormularioProcesso dono = Formulario(PapelDoFormularioDeTeste.Habilitacao);
        FormularioProcesso sai = Formulario(PapelDoFormularioDeTeste.Inscricao);
        FormularioProcesso entra = Formulario(PapelDoFormularioDeTeste.IsencaoTaxa);
        ConfiguracaoDeclarada antes = Configuracao(dono, sai, Item("ANTIGO"), Grupo("ANTIGO"), ApoioFormulariosDoProcesso.Termo("ANTIGO"));
        MudancaDaConfiguracao mudanca = Trocas(antes, entra);

        ConfiguracaoDeclarada depois = antes.Depois(mudanca, GravacaoNoFormulario.DosItens(dono, new([], [], new Dictionary<string, IReadOnlyList<string>>(), [], [])));

        depois.Coleta.Formularios.Should().Equal(dono, entra);
        depois.Coleta.Campos.Should().HaveCount(2).And.OnlyContain(c => c.FormularioId == dono.Id);
        depois.Coleta.GruposColetados.Should().ContainSingle().Which.FormularioId.Should().Be(dono.Id);
        depois.Coleta.TermosExigidos.Should().ContainSingle().Which.FormularioId.Should().Be(dono.Id);
        depois.Coleta.GruposColetados[0].Subitens[0].Should().BeSameAs(depois.Coleta.Campos[1]);
    }

    [Fact]
    public void Depois_TrocaAsColecoes_PreservaAConfiguracaoOriginal()
    {
        FormularioProcesso dono = Formulario(PapelDoFormularioDeTeste.Habilitacao);
        FormularioProcesso outro = Formulario(PapelDoFormularioDeTeste.Inscricao);
        ConfiguracaoDeclarada antes = Configuracao(dono, outro, Item("ANTIGO"), Grupo("ANTIGO"), ApoioFormulariosDoProcesso.Termo("ANTIGO"));
        MudancaDaConfiguracao mudanca = Trocas(antes, Formulario(PapelDoFormularioDeTeste.IsencaoTaxa));

        antes.Depois(mudanca, GravacaoNoFormulario.DosItens(dono, new([], [], new Dictionary<string, IReadOnlyList<string>>(), [], [])));

        antes.Coleta.Formularios.Should().Equal(dono, outro);
        antes.Coleta.Campos[0].DadoCodigo.Should().Be("ANTIGO");
        antes.Coleta.GruposColetados[0].Codigo.Should().Be("ANTIGO");
        antes.Coleta.TermosExigidos[0].Codigo.Should().Be("ANTIGO");
    }

    [Fact]
    public void Depois_PartesRecebidas_NaoAlteraOsVinculos()
    {
        FormularioProcesso dono = Formulario(PapelDoFormularioDeTeste.Habilitacao);
        ConfiguracaoDeclarada antes = Configuracao(dono, Formulario(PapelDoFormularioDeTeste.Inscricao), Item("ANTIGO"), Grupo("ANTIGO"), ApoioFormulariosDoProcesso.Termo("ANTIGO"));
        MudancaDaConfiguracao mudanca = Trocas(antes, Formulario(PapelDoFormularioDeTeste.IsencaoTaxa));

        ConfiguracaoDeclarada depois = antes.Depois(mudanca, GravacaoNoFormulario.DosItens(dono, new([], [], new Dictionary<string, IReadOnlyList<string>>(), [], [])));

        depois.Coleta.Campos[0].DadoCodigo.Should().Be("NOVO");
        depois.Coleta.GruposColetados[0].Codigo.Should().Be("NOVO");
        depois.Coleta.TermosExigidos[0].Codigo.Should().Be("NOVO");
        mudanca.Campos.Entram.Should().OnlyContain(c => c.FormularioId == null);
        mudanca.GruposColetados.Entram[0].FormularioId.Should().BeNull();
        mudanca.GruposColetados.Entram[0].Subitens[0].FormularioId.Should().BeNull();
        mudanca.TermosExigidos.Entram[0].FormularioId.Should().BeNull();
    }

    [Fact]
    public void Depois_ConteudoNovoEListasVazias_MantemIdentidadeDoAlvo()
    {
        FormularioProcesso dono = Formulario(PapelDoFormularioDeTeste.Habilitacao);
        FormularioProcesso outro = Formulario(PapelDoFormularioDeTeste.Inscricao);
        FormularioProcesso conteudo = Formulario(PapelDoFormularioDeTeste.IsencaoTaxa);
        ConfiguracaoDeclarada antes = Configuracao(dono, outro, Item("DADO"), Grupo("GRUPO"), ApoioFormulariosDoProcesso.Termo("TERMO"));

        ConfiguracaoDeclarada depois = antes.Depois(new(), GravacaoNoFormulario.DoCabecalho(dono, conteudo, new([], [], new Dictionary<string, IReadOnlyList<string>>(), [], [])));

        depois.Coleta.Formularios[0].Id.Should().Be(dono.Id);
        depois.Coleta.Formularios[0].Codigo.Should().Be(dono.Codigo);
        depois.Coleta.Formularios[0].Obrigatorio.Should().Be(conteudo.Obrigatorio);
        depois.Coleta.Formularios[1].Should().BeSameAs(outro);
        antes.Coleta.Formularios[0].Should().BeSameAs(dono);
        dono.Obrigatorio.Should().BeTrue();
    }

    private static FormularioProcesso Formulario(PapelDoFormularioDeTeste papel) => LigacaoAoFormulario.FormularioNoPapel(papel);
    private static DadoColetado Item(string codigo) => DadoColetadoDeTeste.Coletando(codigo, 0).Construir();
    private static GrupoColetado Grupo(string codigo) => GrupoColetadoDeTeste.Agrupando(codigo, 1).ComCampos(Item("MEMBRO")).Construir();

    private static ConfiguracaoDeclarada Configuracao(FormularioProcesso dono, FormularioProcesso outro, DadoColetado item, GrupoColetado grupo, TermoExigidoFormulario termo)
    {
        ConfiguracaoDeclarada baseDoTeste = ConfiguracaoDeclaradaDeTeste.Vazia();
        ColetaDeclarada coleta = new([item], [grupo], [dono, outro], [termo], [], [], null);
        return new(baseDoTeste.Identidade, baseDoTeste.Cronograma, baseDoTeste.Avaliacao, baseDoTeste.Vagas, baseDoTeste.Exigencias, coleta, baseDoTeste.DivulgacaoETaxa);
    }

    private static MudancaDaConfiguracao Trocas(ConfiguracaoDeclarada antes, FormularioProcesso entra)
    {
        GrupoColetado grupo = Grupo("NOVO");
        return new()
        {
            Formularios = Troca.Substituindo([antes.Coleta.Formularios[1]], [entra]),
            Campos = Troca.Substituindo(antes.Coleta.Campos, [Item("NOVO"), .. grupo.Subitens]),
            GruposColetados = Troca.Substituindo(antes.Coleta.GruposColetados, [grupo]),
            TermosExigidos = Troca.Substituindo(antes.Coleta.TermosExigidos, [ApoioFormulariosDoProcesso.Termo("NOVO")]),
        };
    }
}
