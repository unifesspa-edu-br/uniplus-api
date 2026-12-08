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
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class CriacaoDoFormularioComCitacoesTests
{
    private static readonly PosicoesEnviadas PosicoesDasPaginas = PosicoesEnviadas.DasPaginasEnviadas([.. ((string[])["DADOS", "REVISAO"]).Select(static (codigo, indice) => new OcorrenciaEnviada(codigo, indice, indice))], PaginasNaoMontadas.Nenhuma);

    [Theory]
    [InlineData("AUSENTE")]
    [InlineData("DECLARADO")]
    [InlineData("INTEGRACAO")]
    public void ConferirFormulario_ItemInicial_UsaAMesmaRecusaDaConferencia(string dado)
    {
        ConfiguracaoDeclarada configuracao = ConfiguracaoDeclaradaDeTeste.Vazia();
        FormularioDeclarado declarado = new(CodigoDoFormulario.Criar("NOVO").Value!, null, true);
        IReadOnlyList<PaginaDoFormulario> paginas = FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao);
        DadoColetado item = Item("CAMPO", 0, dado);
        PosicoesEnviadas posicoes = PosicoesDasPaginas;
        CatalogoDosDadosCitados catalogo = CasosDeCitacaoDosFormularios.Catalogo();
        FieldError recusa = RegrasDosFormularios.ConferirFormulario(configuracao, declarado, null, PaginasEnviadas.TodasMontadas(paginas), catalogo, posicoes, new([item], new HashSet<string>())).Single();
        FieldError esperada = RecusaDaConferencia(configuracao, declarado, paginas, item, catalogo, posicoes);
        recusa.Error.Code.Should().Be(esperada.Error.Code);
        recusa.Error.Message.Should().StartWith(esperada.Error.Message);
        recusa.Field.Should().BeNull();
    }

    [Fact]
    public void ConferirFormulario_ItemEnviadoComBasicoAcrescentado_ApontaIndiceDoPedido()
    {
        FormularioDeclarado declarado = new(CodigoDoFormulario.Criar("NOVO").Value!, null, true);
        PosicoesEnviadas posicoes = PosicoesEnviadas.DasOcorrencias([new("CAMPO", 1, 0)], [], []);
        IReadOnlyList<FieldError> recusas = RegrasDosFormularios.ConferirFormulario(ConfiguracaoDeclaradaDeTeste.Vazia(), declarado, null,
            PaginasEnviadas.TodasMontadas(FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao)), CasosDeCitacaoDosFormularios.Catalogo(),
            posicoes, new([ItemSemCitacao("BASICO"), Item("CAMPO", 1, "INTEGRACAO")], new HashSet<string>()));

        recusas.Select(static erro => (erro.Error.Code, erro.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.CitaDadoDeIntegracao, "itens[0].regras.exibicao[0][0].dado"));
    }

    [Fact]
    public void ConferirFormulario_ItemAcrescentadoPeloServidor_RecusaSemCampo()
    {
        ConfiguracaoDeclarada configuracao = ConfiguracaoDeclaradaDeTeste.Vazia();
        FormularioDeclarado declarado = new(CodigoDoFormulario.Criar("NOVO").Value!, null, true);
        DadoColetado item = Item("CAMPO", 0, "INTEGRACAO");
        IReadOnlyList<FieldError> recusas = RegrasDosFormularios.ConferirFormulario(configuracao, declarado, null,
            PaginasEnviadas.TodasMontadas(FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao)), CasosDeCitacaoDosFormularios.Catalogo(),
            PosicoesDasPaginas, new([item], new HashSet<string>()));
        recusas.Should().ContainSingle().Which.Field.Should().BeNull();
    }

    [Fact]
    public void ConferirFormulario_ItemForaDaSecao_RecusaNasPaginas()
    {
        DadoColetado item = DadoColetadoDeTeste.Coletando("CAMPO", 0).NaSecao("AUSENTE").Construir();
        IReadOnlyList<FieldError> recusas = Conferir([item]);
        recusas.Should().ContainSingle().Which.Field.Should().Be(EstruturaFormulario.CaminhoDasPaginas);
    }

    [Fact]
    public void ConferirFormulario_PaginasInvalidasEItemForaDeSecao_AcumulaRecusas()
    {
        FormularioDeclarado declarado = new(CodigoDoFormulario.Criar("NOVO").Value!, null, true);
        DadoColetado item = DadoColetadoDeTeste.Coletando("CAMPO", 0).NaSecao("AUSENTE")
            .ExibidoQuando(ExibicaoDeTeste.Quando("INTEGRACAO", Operador.Igual, true)).Construir();
        IReadOnlyList<FieldError> recusas = RegrasDosFormularios.ConferirFormulario(ConfiguracaoDeclaradaDeTeste.Vazia(),
            declarado, null, new([], []), CasosDeCitacaoDosFormularios.Catalogo(), PosicoesEnviadas.DasPaginasEnviadas([], PaginasNaoMontadas.Nenhuma), new([item], new HashSet<string>()));
        recusas.Select(static r => (r.Field, r.Error.Code)).Should().Equal(
            ("paginas", EstruturaFormularioErrorCodes.BlocoExigidoAusente),
            ("paginas", EstruturaFormularioErrorCodes.ItemForaDeSecao),
            (null, GrafoFormularioErrorCodes.CitaDadoDeIntegracao));
    }

    [Fact]
    public void ConferirFormulario_PaginaInvalidaEInversaoDeSecoes_AcumulaRecusas()
    {
        FormularioDeclarado declarado = new(CodigoDoFormulario.Criar("NOVO").Value!, null, true);
        PaginaDoFormulario[] paginas = [Secao("A", 0), Secao("B", 1)];
        DadoColetado[] itens = [DadoColetadoDeTeste.Coletando("X", 0).NaSecao("B").Construir(), DadoColetadoDeTeste.Coletando("Y", 1).NaSecao("A").Construir()];
        IReadOnlyList<FieldError> recusas = RegrasDosFormularios.ConferirFormulario(ConfiguracaoDeclaradaDeTeste.Vazia(), declarado, null,
            PaginasEnviadas.TodasMontadas(paginas), CasosDeCitacaoDosFormularios.Catalogo(), PosicoesDasPaginas, new(itens, new HashSet<string>()));
        recusas.Select(static r => (r.Field, r.Error.Code)).Should().Equal(
            ("paginas", EstruturaFormularioErrorCodes.BlocoExigidoAusente), ("paginas", EstruturaFormularioErrorCodes.ItemForaDaOrdemDasSecoes));
    }

    [Fact]
    public void ConferirFormulario_PaginaNaoMontadaEItensDaCriacao_ConfereItensIndependentes()
    {
        FormularioDeclarado declarado = new(CodigoDoFormulario.Criar("NOVO").Value!, null, true);
        DadoColetado[] itens = [DadoColetadoDeTeste.Coletando("X", 0).NaSecao("RECUSADA")
            .ExibidoQuando(ExibicaoDeTeste.Quando("INTEGRACAO", Operador.Igual, true)).Construir(),
            DadoColetadoDeTeste.Coletando("Y", 1).NaSecao("AUSENTE").Construir()];
        PosicoesEnviadas posicoes = PosicoesEnviadas.DasPaginasEnviadas([new("DADOS", 0, 0)], new PaginasNaoMontadas(["RECUSADA"], false));
        IReadOnlyList<FieldError> recusas = RegrasDosFormularios.ConferirFormulario(ConfiguracaoDeclaradaDeTeste.Vazia(), declarado, null,
            new([PaginaEnviada.Montada(Secao("DADOS", 0)), PaginaEnviada.NaoMontada(new(null, null, null, null))], []), CasosDeCitacaoDosFormularios.Catalogo(), posicoes, new(itens, new HashSet<string>()));
        recusas.Select(static r => (r.Field, r.Error.Code)).Should().Equal(
            ("paginas", EstruturaFormularioErrorCodes.ItemForaDeSecao), (null, GrafoFormularioErrorCodes.CitaDadoDeIntegracao));
    }

    private static PaginaDoFormulario Secao(string codigo, int ordem) =>
        PaginaDoFormulario.Criar(new(codigo, ordem, TipoPaginaFormulario.Secao, null), codigo, null, null).Value!;

    [Fact]
    public void ConferirFormulario_ItensComRecusasIndependentes_AcumulaNaOrdem()
    {
        IReadOnlyList<FieldError> recusas = Conferir([Item("A", 0, "AUSENTE"), Item("B", 1, "INTEGRACAO")]);
        recusas.Select(static r => r.Error.Code).Should().Equal(GrafoFormularioErrorCodes.CitaDadoNaoConhecido,
            GrafoFormularioErrorCodes.CitaDadoDeIntegracao);
        recusas.Should().OnlyContain(static r => r.Field == null);
    }

    [Fact]
    public void ConferirFormulario_OrdemRepetidaECitacaoInvalida_RecusaAmbas()
    {
        DadoColetado a = DadoColetadoDeTeste.Coletando("A", 0).Construir();
        DadoColetado b = DadoColetadoDeTeste.Coletando("B", 0).Construir();
        IReadOnlyList<FieldError> recusas = Conferir([a, b, Item("CAMPO", 2, "INTEGRACAO")]);
        recusas.Select(static r => r.Error.Code).Should().Contain(GrafoFormularioErrorCodes.OrdemDuplicada)
            .And.Contain(GrafoFormularioErrorCodes.CitaDadoDeIntegracao);
    }

    [Fact]
    public void ConferirFormulario_DuasOrdensRepetidas_RecusaCadaOrdemUmaVez()
    {
        DadoColetado[] itens = [DadoColetadoDeTeste.Coletando("A", 0).Construir(), DadoColetadoDeTeste.Coletando("B", 0).Construir(),
            DadoColetadoDeTeste.Coletando("C", 1).Construir(), DadoColetadoDeTeste.Coletando("D", 1).Construir()];
        Conferir(itens).Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            (null, GrafoFormularioErrorCodes.OrdemDuplicada), (null, GrafoFormularioErrorCodes.OrdemDuplicada));
    }

    [Fact]
    public void ConferirFormulario_ItensRepetidos_ConfereCitacaoIndependente()
    {
        IReadOnlyList<FieldError> recusas = Conferir([Item("A", 0, "INTEGRACAO"), Item("A", 1, "AUSENTE"), Item("B", 2, "INTEGRACAO")]);
        recusas.Select(static r => (r.Error.Code, r.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.DadoDuplicado, null), (GrafoFormularioErrorCodes.CitaDadoDeIntegracao, null),
            (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, null), (GrafoFormularioErrorCodes.CitaDadoDeIntegracao, null));
    }

    [Fact]
    public void ConferirFormulario_ItensEmCiclo_RecusaOCiclo()
    {
        IReadOnlyList<FieldError> recusas = Conferir([Item("A", 0, "B"), Item("B", 1, "A")]);
        recusas.Should().Contain(r => r.Error.Code == GrafoFormularioErrorCodes.GrafoComCiclo);
    }

    [Fact]
    public void ConferirFormulario_ItemCitaSegundaOpcao_RecusaSemSegundaOpcao()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        processo.DefinirOpcoesDeCurso(new(1, false)).IsSuccess.Should().BeTrue();
        FormularioDeclarado declarado = new(CodigoDoFormulario.Criar("NOVO").Value!, null, true);
        PosicoesEnviadas posicoes = PosicoesDasPaginas;
        Result resultado = processo.DefinirFormulario(declarado, null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao),
            [Item("A", 0, "MODALIDADE_SEGUNDA_OPCAO")], new(null, null), FormularioDeTeste.CatalogoDeTeste, posicoes);
        resultado.Errors.Should().Contain(r => r.Error.Code == GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Theory]
    [InlineData("AUSENTE", GrafoFormularioErrorCodes.CitaDadoNaoConhecido)]
    [InlineData("CAMPO", GrafoFormularioErrorCodes.CitaDadoPosterior)]
    public void ConferirFormulario_PaginaCitaDadoDesconhecidoOuPosterior_Recusa(string dado, string codigo)
    {
        FormularioDeclarado declarado = new(CodigoDoFormulario.Criar("NOVO").Value!, null, true);
        PaginaDoFormulario pagina = PaginaDoFormulario.Criar(new PaginaEstrutura("DADOS", 0, TipoPaginaFormulario.Secao, null),
            "Dados", null, null, ExibicaoDeTeste.Quando(dado, Operador.Igual, true)).Value!;
        IReadOnlyList<PaginaDoFormulario> paginas = [pagina, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao)[1]];
        PosicoesEnviadas posicoes = PosicoesDasPaginas;
        IReadOnlyList<FieldError> recusas = RegrasDosFormularios.ConferirFormulario(ConfiguracaoDeclaradaDeTeste.Vazia(), declarado, null,
            PaginasEnviadas.TodasMontadas(paginas), CasosDeCitacaoDosFormularios.Catalogo(), posicoes, new([Item("CAMPO", 0, "INTEGRACAO")], new HashSet<string>()));
        recusas.Should().Contain(r => r.Error.Code == codigo && r.Field == "paginas[0].exibicao[0][0].dado");
    }

    [Theory]
    [InlineData("AUSENTE")]
    [InlineData("DECLARADO")]
    [InlineData("INTEGRACAO")]
    public void ConferirFormulario_ItemInicial_MesmoCodigoEMensagemDaPublicacao(string dado)
    {
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar();
        ConfiguracaoDeclarada antes = cenario.Processo.Declaracao();
        FormularioDeclarado declarado = new(CodigoDoFormulario.Criar("NOVO").Value!, cenario.FaseDaHabilitacao.Id, true);
        IReadOnlyList<PaginaDoFormulario> paginas = FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao);
        DadoColetado item = Item("CAMPO", 0, dado);
        PosicoesEnviadas posicoes = PosicoesDasPaginas;
        CatalogoDosDadosCitados catalogo = CasosDeCitacaoDosFormularios.Catalogo();
        FieldError gravada = RegrasDosFormularios.ConferirFormulario(antes, declarado, null, PaginasEnviadas.TodasMontadas(paginas), catalogo, posicoes, new([item], new HashSet<string>())).Single();
        FieldError publicada = RecusaDaPublicacao(antes, declarado, paginas, item, catalogo, posicoes);
        gravada.Error.Code.Should().Be(publicada.Error.Code);
        gravada.Error.Message.Should().StartWith(publicada.Error.Message);
        gravada.Field.Should().BeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DefinirFormulario_FaseIndisponivel_AdiaConferenciaDaFase(bool formularioSemFase)
    {
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar();
        Guid? fase = formularioSemFase ? null : cenario.FaseDaInscricao.Id;
        FormularioDeclarado declarado = new(CodigoDoFormulario.Criar("NOVO").Value!, fase, true);
        CatalogoDosDadosCitados catalogo = new(new Dictionary<string, string> { ["MODALIDADE_CONVOCACAO"] = "FASE_AUSENTE" }, [],
            new Dictionary<string, IReadOnlyCollection<string>>())
        { DadosCalculados = ["MODALIDADE_CONVOCACAO"] };
        Result resultado = cenario.Processo.DefinirFormulario(declarado, null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao),
            [Item("CAMPO", 0, "MODALIDADE_CONVOCACAO")], new(null, null), catalogo, PosicoesDasPaginas);
        resultado.Errors.Should().NotContain(e => e.Error.Code == GrafoFormularioErrorCodes.CitaDadoPosterior || e.Error.Code == GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Fact]
    public void DefinirFormulario_NovoProdutorInvalidaCitacaoDeOutroFormulario_RecusaSemCampo()
    {
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar();
        ProcessoSeletivo processo = cenario.Processo;
        CatalogoDosDadosCitados catalogo = CatalogoComDadoCalculado();
        FormularioProcesso inscricao = processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!;
        DadoColetado[] itens = [.. processo.Declaracao().Coleta.ItensDo(inscricao), Item("REFERENCIA", 100, "CALCULADO")];
        Result inicial = processo.DefinirDadosColetados(inscricao.Codigo, itens, catalogo, null, FormularioDeTeste.PosicoesDosItens(itens, null));
        inicial.IsSuccess.Should().BeTrue(string.Join("; ", inicial.Errors.Select(static e => e.Error.Message)));
        FormularioDeclarado novo = new(CodigoDoFormulario.Criar("NOVO").Value!, cenario.FaseDaHabilitacao.Id, true);
        Result resultado = processo.DefinirFormulario(novo, null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao),
            [ItemSemCitacao("CALCULADO")], new(null, null), catalogo, PosicoesDasPaginas);
        resultado.Errors.Should().Contain(r => r.Field == null && r.Error.Message.Contains("deixaria de ser conhecido", StringComparison.Ordinal));
    }

    private static CatalogoDosDadosCitados CatalogoComDadoCalculado() =>
        FormularioDeTeste.CatalogoDeTeste with
        { FaseDoCatalogoPorDado = new Dictionary<string, string> { ["CALCULADO"] = "INSCRICAO" }, DadosCalculados = ["CALCULADO"] };

    private static DadoColetado ItemSemCitacao(string codigo) => DadoColetadoDeTeste.Coletando(codigo, 0).NaSecao("DADOS").Construir();

    private static FieldError RecusaDaPublicacao(ConfiguracaoDeclarada antes, FormularioDeclarado declarado,
        IReadOnlyList<PaginaDoFormulario> paginas, DadoColetado item, CatalogoDosDadosCitados catalogo, PosicoesEnviadas posicoes)
    {
        FormularioProcesso formulario = FormularioProcesso.Proposto(declarado, paginas);
        MudancaDaConfiguracao mudanca = new() { Formularios = Troca.Acrescentando([formulario]), Campos = Troca.Acrescentando([item]) };
        ConhecimentoDosDados conhecimento = ConhecimentoDosDados.Da(antes.Depois(mudanca, GravacaoNoFormulario.DaCriacao(formulario, posicoes)), catalogo);
        return ConferenciaDasRegrasDosFormularios.DoFormulario(conhecimento, formulario, MomentoDaConferencia.Publicacao).Single();
    }

    private static IReadOnlyList<FieldError> Conferir(IReadOnlyList<DadoColetado> itens)
    {
        FormularioDeclarado declarado = new(CodigoDoFormulario.Criar("NOVO").Value!, null, true);
        PosicoesEnviadas posicoes = PosicoesDasPaginas;
        return RegrasDosFormularios.ConferirFormulario(ConfiguracaoDeclaradaDeTeste.Vazia(), declarado, null,
            PaginasEnviadas.TodasMontadas(FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao)), CasosDeCitacaoDosFormularios.Catalogo(), posicoes, new(itens, new HashSet<string>()));
    }

    private static FieldError RecusaDaConferencia(ConfiguracaoDeclarada configuracao, FormularioDeclarado declarado,
        IReadOnlyList<PaginaDoFormulario> paginas, DadoColetado item, CatalogoDosDadosCitados catalogo, PosicoesEnviadas posicoes)
    {
        FormularioProcesso formulario = FormularioProcesso.Proposto(declarado, paginas);
        MudancaDaConfiguracao mudanca = new() { Formularios = Troca.Acrescentando([formulario]), Campos = Troca.Acrescentando([item]) };
        GravacaoNoFormulario gravacao = GravacaoNoFormulario.DaCriacao(formulario, posicoes);
        ConhecimentoDosDados conhecimento = ConhecimentoDosDados.Da(configuracao.Depois(mudanca, gravacao), catalogo);
        return ConferenciaDasRegrasDosFormularios.DoFormulario(conhecimento, formulario, MomentoDaConferencia.CriacaoDoFormulario).Single();
    }

    private static DadoColetado Item(string codigo, int ordem, string citado) => DadoColetadoDeTeste.Coletando(codigo, ordem)
        .NaSecao("DADOS").ExibidoQuando(ExibicaoDeTeste.Quando(citado, Operador.Igual, true)).Construir();
}
