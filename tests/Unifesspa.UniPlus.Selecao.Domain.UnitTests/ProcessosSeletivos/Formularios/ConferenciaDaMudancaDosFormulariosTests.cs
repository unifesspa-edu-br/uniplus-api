namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static ApoioDaConferenciaDosFormularios;

public sealed class ConferenciaDaMudancaDosFormulariosTests
{
    [Fact]
    public void Conferir_DadoRecusadoCitadoAntesDeSuaOrdem_MantemRecusaDeOrdem()
    {
        FormularioProcesso formulario = Formulario(PapelDoFormularioDeTeste.Inscricao);
        ConfiguracaoDeclarada antes = Configuracao([formulario], []);
        MudancaDaConfiguracao mudanca = new() { Campos = Troca.Acrescentando([Item("A", 0, "X"), Item("X", 1)]) };
        GravacaoNoFormulario gravacao = Gravacao(formulario, "A", "X") with { DadosNaoJulgados = new HashSet<string> { "X" } };

        IReadOnlyList<FieldError> recusas = ConferenciaDaMudancaDosFormularios.Conferir(antes, mudanca, CatalogoDosDadosCitados.Vazio, gravacao);

        recusas.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.CitaDadoPosterior, "itens[0].regras.exibicao[0][0].dado"));
    }

    [Theory]
    [InlineData("BASE", "BASE")]
    [InlineData("MAIOR_IDADE_MEMBRO_FAMILIA", "DATA_NASCIMENTO_MEMBRO_FAMILIA")]
    [InlineData("DERIVADO", "BASE")]
    [InlineData("DERIVADO", "INFORMADO")]
    public void Conferir_CitacaoIndiretaDeDadoRecusado_OmiteSomenteConsequencia(string citado, string recusado)
    {
        FormularioProcesso formulario = Formulario(PapelDoFormularioDeTeste.Inscricao);
        ConfiguracaoDeclarada antes = Configuracao([formulario], []);
        MudancaDaConfiguracao mudanca = new() { Campos = Troca.Acrescentando([Item("A", 0, citado), Item("B", 1, "OUTRO")]) };
        CatalogoDosDadosCitados catalogo = CatalogoDosDadosCitados.Vazio with
        {
            DependenciasDosDerivados = new Dictionary<string, IReadOnlyCollection<string>>
            { ["DERIVADO"] = ["INTERMEDIARIO"], ["INTERMEDIARIO"] = ["BASE", "INFORMADO"] }
        };
        GravacaoNoFormulario gravacao = Gravacao(formulario, "A", "B") with { DadosNaoJulgados = new HashSet<string> { recusado } };

        IReadOnlyList<FieldError> recusas = ConferenciaDaMudancaDosFormularios.Conferir(antes, mudanca, catalogo, gravacao);

        recusas.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, "itens[1].regras.exibicao[0][0].dado"));
    }

    [Fact]
    public void Conferir_CitacaoNoSegundoItemRepetido_ApontaSegundaPosicao()
    {
        FormularioProcesso formulario = Formulario(PapelDoFormularioDeTeste.Inscricao);
        ConfiguracaoDeclarada antes = Configuracao([formulario], []);
        MudancaDaConfiguracao mudanca = new() { Campos = Troca.Acrescentando([Item("A", 0), Item("A", 1, "AUSENTE")]) };

        IReadOnlyList<FieldError> recusas = ConferenciaDaMudancaDosFormularios.Conferir(antes, mudanca, CatalogoDosDadosCitados.Vazio, Gravacao(formulario, "A", "A"));

        recusas.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, "itens[1].regras.exibicao[0][0].dado"));
    }

    [Fact]
    public void Conferir_ItensEnviadosSemFase_AcumulaRecusasNaOrdemDaConferencia()
    {
        FormularioProcesso formulario = Formulario(PapelDoFormularioDeTeste.Inscricao);
        ConfiguracaoDeclarada antes = Configuracao([formulario], []);
        MudancaDaConfiguracao mudanca = new() { Campos = Troca.Acrescentando([Item("A", 0, "AUSENTE"), Item("B", 1, "INTEGRACAO")]) };
        CatalogoDosDadosCitados catalogo = CatalogoDosDadosCitados.Vazio with { DadosDeIntegracao = ["INTEGRACAO"] };

        IReadOnlyList<FieldError> recusas = ConferenciaDaMudancaDosFormularios.Conferir(antes, mudanca, catalogo, GravacaoNoFormulario.DosItens(formulario, PosicoesEnviadas.DasOcorrencias([new("B", 1, 0), new("A", 0, 1)], [], [])));

        recusas.Select(static r => r.Field).Should().Equal("itens[1].regras.exibicao[0][0].dado", "itens[0].regras.exibicao[0][0].dado");
        recusas.Select(static r => r.Error.Code).Should().Equal(GrafoFormularioErrorCodes.CitaDadoNaoConhecido, GrafoFormularioErrorCodes.CitaDadoDeIntegracao);
    }

    [Theory]
    [InlineData("AUSENTE")]
    [InlineData("DECLARADO")]
    [InlineData("DERIVADO")]
    [InlineData("INTEGRACAO")]
    [InlineData("MODALIDADE_SEGUNDA_OPCAO")]
    public void Conferir_GravacaoDeItemEMesmoEstadoNaPublicacao_Concordam(string dado)
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        processo.DefinirOpcoesDeCurso(new(1, false)).IsSuccess.Should().BeTrue();
        FormularioProcesso formulario = processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!;
        ConfiguracaoDeclarada antes = processo.Declaracao();
        MudancaDaConfiguracao mudanca = new() { Campos = Troca.Substituindo(antes.Coleta.CamposDo(formulario), [Item("NOVO", 0, dado)]) };
        CatalogoDosDadosCitados catalogo = CatalogoParaAsCitacoes();
        GravacaoNoFormulario gravacao = Gravacao(formulario, "NOVO");
        FieldError gravada = ConferenciaDaMudancaDosFormularios.Conferir(antes, mudanca, catalogo, gravacao).Single();
        FieldError publicada = ConferenciaDasRegrasDosFormularios.Conferir(ConhecimentoDosDados.Da(antes.Depois(mudanca, gravacao), catalogo)).Single();

        gravada.Error.Should().Be(publicada.Error);
        publicada.Field.Should().EndWith("itens[0].exibicao[0][0].codigoDoDado");
    }

    [Theory]
    [InlineData("AUSENTE")]
    [InlineData("DECLARADO")]
    [InlineData("DERIVADO")]
    [InlineData("INTEGRACAO")]
    public void Conferir_GravacaoDeGrupoEMesmoEstadoNaPublicacao_Concordam(string dado)
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        FormularioProcesso formulario = processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!;
        ConfiguracaoDeclarada antes = processo.Declaracao();
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando("GRUPO", 0).ExibidoQuando(ExibicaoDeTeste.Quando(dado, Operador.Igual, true))
            .ComCampos(Item("MEMBRO", 0)).Construir();
        MudancaDaConfiguracao mudanca = new() { Campos = Troca.Substituindo(antes.Coleta.CamposDo(formulario), grupo.Subitens), GruposColetados = Troca.Acrescentando([grupo]) };
        CatalogoDosDadosCitados catalogo = CatalogoParaAsCitacoes();
        PosicoesEnviadas posicoes = PosicoesEnviadas.DasOcorrencias([], [new("GRUPO", 0, 0)], [[new("MEMBRO", 0, 0)]]);
        GravacaoNoFormulario gravacao = GravacaoNoFormulario.DosItens(formulario, posicoes);
        FieldError gravada = ConferenciaDaMudancaDosFormularios.Conferir(antes, mudanca, catalogo, gravacao).Single();
        FieldError publicada = ConferenciaDasRegrasDosFormularios.Conferir(ConhecimentoDosDados.Da(antes.Depois(mudanca, gravacao), catalogo)).Single();
        gravada.Error.Should().Be(publicada.Error);
        publicada.Field.Should().EndWith("grupos[0].exibicao[0][0].codigoDoDado");
    }

    [Fact]
    public void Conferir_CicloNaGravacaoENaPublicacao_MesmasRecusas()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        FormularioProcesso formulario = processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!;
        ConfiguracaoDeclarada antes = processo.Declaracao();
        MudancaDaConfiguracao mudanca = new() { Campos = Troca.Substituindo(antes.Coleta.CamposDo(formulario), [Item("A", 0, "B"), Item("B", 1, "A")]) };
        GravacaoNoFormulario gravacao = Gravacao(formulario, "A", "B");
        CatalogoDosDadosCitados catalogo = CatalogoParaAsCitacoes();

        IReadOnlyList<FieldError> gravadas = ConferenciaDaMudancaDosFormularios.Conferir(antes, mudanca, catalogo, gravacao);
        IReadOnlyList<FieldError> publicadas = ConferenciaDasRegrasDosFormularios.Conferir(ConhecimentoDosDados.Da(antes.Depois(mudanca, gravacao), catalogo));

        gravadas.Select(static e => e.Error.Code).Should().Equal(publicadas.Select(static e => e.Error.Code));
        gravadas.Should().Contain(e => e.Error.Code == GrafoFormularioErrorCodes.GrafoComCiclo);
    }

    [Fact]
    public void Conferir_CampoDeGrupoForaDoGrupo_MesmaRecusaNaPublicacao()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        FormularioProcesso formulario = processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!;
        ConfiguracaoDeclarada antes = processo.Declaracao();
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando("GRUPO", 0).ComCampos(Item("MEMBRO", 0)).Construir();
        MudancaDaConfiguracao mudanca = new() { Campos = Troca.Substituindo(antes.Coleta.CamposDo(formulario), [Item("A", 1, "MEMBRO"), .. grupo.Subitens]), GruposColetados = Troca.Acrescentando([grupo]) };
        PosicoesEnviadas posicoes = PosicoesEnviadas.DasOcorrencias([new("A", 1, 0)], [new("GRUPO", 0, 0)], [[new("MEMBRO", 0, 0)]]);
        GravacaoNoFormulario gravacao = GravacaoNoFormulario.DosItens(formulario, posicoes);
        CatalogoDosDadosCitados catalogo = CatalogoParaAsCitacoes();
        FieldError gravada = ConferenciaDaMudancaDosFormularios.Conferir(antes, mudanca, catalogo, gravacao).Single();
        FieldError publicada = ConferenciaDasRegrasDosFormularios.Conferir(ConhecimentoDosDados.Da(antes.Depois(mudanca, gravacao), catalogo)).Single();

        gravada.Error.Should().Be(publicada.Error);
        gravada.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoDeMembroForaDoGrupo);
    }

    [Fact]
    public void Conferir_ItemAcrescentadoSemPosicaoEnviada_RecusaSemCampo()
    {
        FormularioProcesso formulario = Formulario(PapelDoFormularioDeTeste.Inscricao);
        ConfiguracaoDeclarada antes = Configuracao([formulario], []);
        MudancaDaConfiguracao mudanca = new() { Campos = Troca.Acrescentando([Item("ACRESCENTADO", 0, "AUSENTE")]) };

        FieldError recusa = ConferenciaDaMudancaDosFormularios.Conferir(antes, mudanca, CatalogoDosDadosCitados.Vazio, Gravacao(formulario)).Single();

        recusa.Field.Should().BeNull();
        recusa.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
        recusa.Error.Message.Should().Be("A regra cita dado que não é conhecido no formulário. Formulário: INSCRICAO; regra: o item 'ACRESCENTADO'.");
    }

    [Fact]
    public void Conferir_DefeitoAntigoEmParteNaoEnviada_NaoRecusa()
    {
        FormularioProcesso formulario = Formulario(PapelDoFormularioDeTeste.Inscricao);
        DadoColetado item = Item("A", 0, "AUSENTE").Em(formulario);
        ConfiguracaoDeclarada antes = Configuracao([formulario], [item]);
        GravacaoNoFormulario gravacao = GravacaoNoFormulario.DosTermos(formulario, ApoioDaConferenciaDosFormularios.Posicoes());

        ConferenciaDaMudancaDosFormularios.Conferir(antes, new(), CatalogoDosDadosCitados.Vazio, gravacao).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_RemocaoDeDadoCitadoPorItemNaoEnviado_RecusaSemCampo()
    {
        FormularioProcesso formulario = Formulario(PapelDoFormularioDeTeste.Inscricao);
        DadoColetado origem = Item("ORIGEM", 0).Em(formulario);
        DadoColetado citante = Item("CITANTE", 1, "ORIGEM").Em(formulario);
        ConfiguracaoDeclarada antes = Configuracao([formulario], [origem, citante]);
        MudancaDaConfiguracao mudanca = new() { Campos = Troca.Substituindo([origem], []) };

        FieldError recusa = ConferenciaDaMudancaDosFormularios.Conferir(antes, mudanca, CatalogoDosDadosCitados.Vazio, GravacaoNoFormulario.DosTermos(formulario, ApoioDaConferenciaDosFormularios.Posicoes())).Single();

        recusa.Field.Should().BeNull();
        recusa.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
        recusa.Error.Message.Should().Be("O dado 'ORIGEM', citado por o item 'CITANTE' do formulário de INSCRICAO, deixaria de ser conhecido por ele.");
    }

    [Fact]
    public void Conferir_ListaEnviadaVazia_IdentificaFormularioAlvo()
    {
        FormularioProcesso formulario = Formulario(PapelDoFormularioDeTeste.Inscricao);
        ConfiguracaoDeclarada antes = Configuracao([formulario], []);

        ConferenciaDaMudancaDosFormularios.Conferir(antes, new(), CatalogoDosDadosCitados.Vazio, Gravacao(formulario)).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_RemocaoDeDadoCitadoPorOutroFormulario_RecusaSemCampo()
    {
        FormularioProcesso inscricao = Formulario(PapelDoFormularioDeTeste.Inscricao);
        FormularioProcesso habilitacao = Formulario(PapelDoFormularioDeTeste.Habilitacao);
        DadoColetado origem = Item("ORIGEM", 0).Em(inscricao);
        DadoColetado citante = Item("CITANTE", 1, "ORIGEM").Em(habilitacao);
        ConfiguracaoDeclarada antes = Configuracao([inscricao, habilitacao], [origem, citante]);
        MudancaDaConfiguracao mudanca = new() { Campos = Troca.Substituindo([origem], []) };

        FieldError recusa = ConferenciaDaMudancaDosFormularios.Conferir(antes, mudanca, CatalogoDosDadosCitados.Vazio, Gravacao(inscricao)).Single();

        recusa.Field.Should().BeNull();
        recusa.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
        recusa.Error.Message.Should().Be("O dado 'ORIGEM', citado por o item 'CITANTE' do formulário de HABILITACAO, deixaria de ser conhecido por ele.");
    }

    [Fact]
    public void Conferir_TrocaQuePreservaDadoCitado_NaoRecusa()
    {
        FormularioProcesso formulario = Formulario(PapelDoFormularioDeTeste.Inscricao);
        DadoColetado origem = Item("ORIGEM", 0).Em(formulario);
        DadoColetado citante = Item("CITANTE", 1, "ORIGEM").Em(formulario);
        ConfiguracaoDeclarada antes = Configuracao([formulario], [origem, citante]);
        MudancaDaConfiguracao mudanca = new() { Campos = Troca.Substituindo([origem], [Item("ORIGEM", 0)]) };

        ConferenciaDaMudancaDosFormularios.Conferir(antes, mudanca, CatalogoDosDadosCitados.Vazio, Gravacao(formulario, "ORIGEM", "CITANTE")).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_ListaVaziaEmOutroFormulario_ComDefeitoAntigoNaoRecusa()
    {
        FormularioProcesso inscricao = Formulario(PapelDoFormularioDeTeste.Inscricao);
        FormularioProcesso habilitacao = Formulario(PapelDoFormularioDeTeste.Habilitacao);
        DadoColetado defeituoso = Item("CITANTE", 0, "AUSENTE").Em(habilitacao);
        ConfiguracaoDeclarada antes = Configuracao([inscricao, habilitacao], [defeituoso]);

        ConferenciaDaMudancaDosFormularios.Conferir(antes, new(), CatalogoDosDadosCitados.Vazio, Gravacao(inscricao)).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_CatalogoNulo_LancaExcecao()
    {
        FormularioProcesso formulario = Formulario(PapelDoFormularioDeTeste.Inscricao);
        ConfiguracaoDeclarada antes = Configuracao([formulario], []);
        Action conferir = () => ConferenciaDaMudancaDosFormularios.Conferir(antes, new(), null!, Gravacao(formulario));

        conferir.Should().Throw<ArgumentNullException>().WithParameterName("catalogo");
    }

    private static CatalogoDosDadosCitados CatalogoParaAsCitacoes() => FormularioDeTeste.CatalogoDeTeste with
    {
        DadosDeclarados = ["DECLARADO"],
        DadosDeIntegracao = ["INTEGRACAO"],
        DependenciasDosDerivados = new Dictionary<string, IReadOnlyCollection<string>>(FormularioDeTeste.CatalogoDeTeste.DependenciasDosDerivados)
        { ["DERIVADO"] = ["AUSENTE"] },
    };

    private static FormularioProcesso Formulario(PapelDoFormularioDeTeste papel) => LigacaoAoFormulario.FormularioNoPapel(papel);
    private static DadoColetado Item(string codigo, int ordem, string? citado = null) => DadoColetadoDeTeste.Coletando(codigo, ordem)
        .ExibidoQuando(citado is null ? null : ExibicaoDeTeste.Quando(citado, Operador.Igual, true)).Construir();
    private static GravacaoNoFormulario Gravacao(FormularioProcesso formulario, params string[] itens) => GravacaoNoFormulario.DosItens(formulario, ApoioDaConferenciaDosFormularios.Posicoes(itens));


}
