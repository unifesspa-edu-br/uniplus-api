namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// §6 — o grafo de dependência conjunto: campo e dado como nós distintos, as quatro
/// classes de aresta (produção, pré-condição, derivação, gatilho), a aciclicidade sobre as quatro
/// juntas e a ordenação topológica determinística. A validação estrutural das componentes (forma
/// das condições, unicidade) é das factories de cada entidade; aqui prova-se o grafo montado.
/// </summary>
public sealed class GrafoDependenciaConjuntaTests
{
    private static readonly FormatosPermitidos Qualquer = FormatosPermitidos.Criar(true, null).Value!;

    private static readonly FormularioProcesso FormularioDaInscricao = LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.Inscricao);

    private static readonly FormularioProcesso FormularioDaHabilitacao = LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.Habilitacao);

    private static DadoColetado Declarado(string codigo, int ordem, params string[] citados) =>
        DadoColetadoDeTeste.Coletando(codigo, ordem)
            .DoTipo(TipoDeCampo.EscolhaUnica)
            .ExibidoQuando(ExibicaoDeTeste.QuandoTodas([.. citados.Select(static c => (c, Operador.Igual, (object)true))]))
            .Construir()
            .Em(FormularioDaInscricao);

    private static ConfiguracaoDerivacaoDado Derivado(string codigo, params string[] citados) =>
        ConfiguracaoDerivacaoDado.Criar(codigo,
        [
            RegraDerivacaoConfigurada.Criar(0, "ALGUM_CODIGO",
                [.. citados.Select(static (c, i) => CondicaoRegraDerivacao.Criar(
                    1, c, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!,
        ]).Value!;

    private static DocumentoExigido ExigenciaGatilhadaPor(string dado) =>
        new Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "DOC", "Documento", "CAT", ProtecaoDoDocumentoDeTeste.Pessoal))
            .ComMomento(new MomentoDaExigencia(Guid.CreateVersion7(), null, FormularioDeTeste.FormularioDaInscricao))
            .ComAplicabilidade(new AplicabilidadeDaExigencia(Aplicabilidade.Condicional, [CondicaoGatilho.Criar(0, dado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!]))
            .ComIndeferimento(new IndeferimentoDoDocumento(false, null, []))
            .ComRequisitos(new RequisitosDoDocumento(Qualquer, null, null, null))
            .ComDados(null)
            .Criar().Value!;

    private static Result<GrafoDependenciaConjunta> Construir(
        IReadOnlyCollection<DadoColetado>? dados = null,
        IReadOnlyCollection<ConfiguracaoDerivacaoDado>? derivacoes = null,
        IReadOnlyCollection<DocumentoExigido>? exigencias = null,
        IReadOnlyCollection<FormularioProcesso>? formularios = null,
        IReadOnlyCollection<TermoExigidoFormulario>? termos = null) =>
        GrafoDependenciaConjunta.Construir(dados ?? [], derivacoes ?? [], exigencias ?? [], formularios ?? [FormularioDaInscricao, FormularioDaHabilitacao], termos ?? []);

    private static PredicadoDnf Cita(string dado) =>
        PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar(dado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!;

    private static DadoColetado NoFormulario(FormularioProcesso formulario, string codigo, int ordem, string secao) =>
        DadoColetadoDeTeste.Coletando(codigo, ordem).NaSecao(secao).Construir().Em(formulario);

    private static int Posicao(GrafoDependenciaConjunta grafo, TipoDeParteDaConfiguracao classe, string codigo) =>
        grafo.OrdemDeColeta.ToList().FindIndex(n => n.Tipo == classe && n.Codigo == codigo);

    [Fact(DisplayName = "Aresta de produção existe e põe o campo antes do dado na ordem topológica")]
    public void Producao_CampoAntesDoDado()
    {
        Result<GrafoDependenciaConjunta> resultado = Construir(dados: [Declarado("PCD", 0)]);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        GrafoDependenciaConjunta grafo = resultado.Value!;

        grafo.Dependencias.Should().ContainSingle(a =>
            a.Motivo == MotivoDaDependencia.InformaDado
            && a.Origem.Tipo == TipoDeParteDaConfiguracao.Campo && a.Origem.Codigo == "PCD"
            && a.Destino.Tipo == TipoDeParteDaConfiguracao.Dado && a.Destino.Codigo == "PCD");
        Posicao(grafo, TipoDeParteDaConfiguracao.Campo, "PCD").Should().BeLessThan(Posicao(grafo, TipoDeParteDaConfiguracao.Dado, "PCD"));
    }

    [Fact(DisplayName = "O derivado do sistema citado entra no grafo pela dependência declarada pelo mecanismo dele")]
    public void DerivadoDoSistemaCitado_EntraPelaDependencia()
    {
        DadoColetado dataDeNascimento = Declarado("DATA_NASCIMENTO", 0);
        DadoColetado responsavel = Declarado("RESPONSAVEL_LEGAL", 1, "FAIXA_ETARIA");

        IReadOnlyList<DependenciaEntrePartes> arestas = Construir([dataDeNascimento, responsavel], [], []).Value!.Dependencias;

        arestas.Should().Contain(a => a.Motivo == MotivoDaDependencia.CalculaDado && a.Origem.Codigo == "DATA_NASCIMENTO" && a.Destino.Codigo == "FAIXA_ETARIA");
        arestas.Should().Contain(a => a.Motivo == MotivoDaDependencia.CondicionaExibicao
            && a.Origem.Codigo == "FAIXA_ETARIA" && a.Destino.Tipo == TipoDeParteDaConfiguracao.Campo && a.Destino.Codigo == "RESPONSAVEL_LEGAL");
    }

    [Fact(DisplayName = "O derivado do sistema que nenhuma regra cita fica fora do grafo")]
    public void DerivadoDoSistemaNaoCitado_FicaFora()
    {
        Construir([Declarado("DATA_NASCIMENTO", 0)], [], []).Value!.Dependencias
            .Should().NotContain(static a => a.Destino.Codigo == "FAIXA_ETARIA");
    }

    /// <summary>
    /// PCD declarado (produção); CONCORRER_PCD declarado gatado por PCD (pré-condição); MODALIDADE derivado de
    /// CONCORRER_PCD (derivação); exigência gatilhada por MODALIDADE (gatilho).
    /// </summary>
    [Fact(DisplayName = "As quatro classes de aresta são montadas das componentes da configuração")]
    public void QuatroClassesDeAresta_Montadas()
    {
        Result<GrafoDependenciaConjunta> resultado = Construir(
            [Declarado("PCD", 0), Declarado("CONCORRER_PCD", 1, "PCD")], [Derivado("MODALIDADE", "CONCORRER_PCD")], [ExigenciaGatilhadaPor("MODALIDADE")]);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        IReadOnlyList<DependenciaEntrePartes> arestas = resultado.Value!.Dependencias;
        arestas.Should().Contain(a => a.Motivo == MotivoDaDependencia.CondicionaExibicao
            && a.Origem.Codigo == "PCD" && a.Destino.Tipo == TipoDeParteDaConfiguracao.Campo && a.Destino.Codigo == "CONCORRER_PCD");
        arestas.Should().Contain(a => a.Motivo == MotivoDaDependencia.CalculaDado
            && a.Origem.Codigo == "CONCORRER_PCD" && a.Destino.Tipo == TipoDeParteDaConfiguracao.Dado && a.Destino.Codigo == "MODALIDADE");
        arestas.Should().Contain(a => a.Motivo == MotivoDaDependencia.CondicionaExigencia
            && a.Origem.Codigo == "MODALIDADE" && a.Destino.Tipo == TipoDeParteDaConfiguracao.Exigencia);
        arestas.Should().Contain(a => a.Motivo == MotivoDaDependencia.InformaDado && a.Origem.Codigo == "PCD");
    }

    [Fact(DisplayName = "Ordem topológica respeita todas as arestas: campo→dado→campo dependente→derivado→exigência")]
    public void OrdemTopologica_RespeitaTodasAsArestas()
    {
        DadoColetado pcd = Declarado("PCD", 0);
        DadoColetado concorrer = Declarado("CONCORRER_PCD", 1, "PCD");
        ConfiguracaoDerivacaoDado modalidade = Derivado("MODALIDADE", "CONCORRER_PCD");
        DocumentoExigido laudo = ExigenciaGatilhadaPor("MODALIDADE");

        GrafoDependenciaConjunta grafo = Construir([pcd, concorrer], [modalidade], [laudo]).Value!;

        Posicao(grafo, TipoDeParteDaConfiguracao.Dado, "PCD")
            .Should().BeLessThan(Posicao(grafo, TipoDeParteDaConfiguracao.Campo, "CONCORRER_PCD"), "a pré-condição precede o campo gatado");
        Posicao(grafo, TipoDeParteDaConfiguracao.Dado, "CONCORRER_PCD")
            .Should().BeLessThan(Posicao(grafo, TipoDeParteDaConfiguracao.Dado, "MODALIDADE"), "a derivação precede o derivado");
        int exigencia = grafo.OrdemDeColeta.ToList().FindIndex(n => n.Tipo == TipoDeParteDaConfiguracao.Exigencia);
        Posicao(grafo, TipoDeParteDaConfiguracao.Dado, "MODALIDADE")
            .Should().BeLessThan(exigencia, "o gatilho precede a exigência");
    }

    [Fact(DisplayName = "A ordem topológica é determinística: mesma configuração, mesma ordem")]
    public void OrdemTopologica_Deterministica()
    {
        DadoColetado a = Declarado("A", 0);
        DadoColetado b = Declarado("B", 1);
        DadoColetado c = Declarado("C", 2);

        List<string> ordem1 = [.. Construir([a, b, c]).Value!.OrdemDeColeta.Select(n => n.Rotulo)];
        List<string> ordem2 = [.. Construir([c, b, a]).Value!.OrdemDeColeta.Select(n => n.Rotulo)];

        ordem2.Should().Equal(ordem1, "a ordem não depende da ordem de entrada das componentes");
    }

    [Fact(DisplayName = "A ordem topológica respeita a posição de coleta configurada, não a ordem dos códigos")]
    public void OrdemTopologica_RespeitaOrdemConfigurada_NaoOsCodigos()
    {
        // Dois dados independentes cujos códigos ordenam ao contrário da configuração: Z na ordem 0,
        // A na ordem 1. A ordem de coleta é a configurada (Z antes de A), não a alfabética.
        DadoColetado z = Declarado("Z", 0);
        DadoColetado a = Declarado("A", 1);

        GrafoDependenciaConjunta grafo = Construir([z, a]).Value!;

        Posicao(grafo, TipoDeParteDaConfiguracao.Dado, "Z")
            .Should().BeLessThan(Posicao(grafo, TipoDeParteDaConfiguracao.Dado, "A"), "Z é coletado antes (ordem 0), apesar de 'A' < 'Z'");
        Posicao(grafo, TipoDeParteDaConfiguracao.Campo, "Z")
            .Should().BeLessThan(Posicao(grafo, TipoDeParteDaConfiguracao.Campo, "A"));
    }

    [Fact(DisplayName = "Dado derivado que gata um campo intermediário é coletado antes de um campo posterior independente")]
    public void Derivado_HerdaPosicaoDoCampoQueGata()
    {
        // A@0 → deriva D → D gata Campo(B@1); C@2 independente. Sem herdar a posição, D (sentinela)
        // deixaria C@2 furar a fila de B@1. Com a ordem efetiva, D herda a posição de B (1) e B sai
        // antes de C.
        DadoColetado a = Declarado("A", 0);
        ConfiguracaoDerivacaoDado d = Derivado("D", "A");
        DadoColetado b = Declarado("B", 1, "D");
        DadoColetado c = Declarado("C", 2);

        GrafoDependenciaConjunta grafo = Construir([a, b, c], [d]).Value!;

        Posicao(grafo, TipoDeParteDaConfiguracao.Dado, "D")
            .Should().BeLessThan(Posicao(grafo, TipoDeParteDaConfiguracao.Campo, "C"), "o derivado que gata B@1 é coletado antes de C@2");
        Posicao(grafo, TipoDeParteDaConfiguracao.Campo, "B")
            .Should().BeLessThan(Posicao(grafo, TipoDeParteDaConfiguracao.Campo, "C"), "B@1 não é furado por C@2 apesar de esperar a derivação");
    }

    [Fact(DisplayName = "Nós e arestas expostos são determinísticos — não dependem da ordem de entrada")]
    public void NosEArestas_Deterministicos()
    {
        DadoColetado pcd = Declarado("PCD", 0);
        DadoColetado concorrer = Declarado("CONCORRER_PCD", 1, "PCD");
        ConfiguracaoDerivacaoDado modalidade = Derivado("MODALIDADE", "CONCORRER_PCD");

        GrafoDependenciaConjunta g1 = Construir([pcd, concorrer], [modalidade]).Value!;
        GrafoDependenciaConjunta g2 = Construir([concorrer, pcd], [modalidade]).Value!;

        g2.Partes.Select(n => n.Rotulo).Should().Equal(g1.Partes.Select(n => n.Rotulo));
        g2.Dependencias.Select(a => $"{a.Motivo}:{a.Origem.Rotulo}->{a.Destino.Rotulo}")
            .Should().Equal(g1.Dependencias.Select(a => $"{a.Motivo}:{a.Origem.Rotulo}->{a.Destino.Rotulo}"));
    }

    [Fact(DisplayName = "Ciclo pelas quatro classes juntas é recusado com erro nomeado")]
    public void CicloConjunto_Recusado()
    {
        // Cross-class: A declarado com pré-condição citando MODALIDADE (Dado(MODALIDADE)→Campo(A));
        // MODALIDADE derivado de A (Dado(A)→Dado(MODALIDADE)); produção Campo(A)→Dado(A).
        // Ciclo: Campo(A) → Dado(A) → Dado(MODALIDADE) → Campo(A). Nenhuma factory de componente o
        // pega (a de DadoColetado só barra auto-referência); o grafo conjunto sim.
        DadoColetado a = Declarado("A", 0, "MODALIDADE");
        ConfiguracaoDerivacaoDado modalidade = Derivado("MODALIDADE", "A");

        Result<GrafoDependenciaConjunta> resultado = Construir([a], [modalidade]);

        resultado.IsFailure.Should().BeTrue("as quatro classes juntas formam um ciclo");
        resultado.Error!.Code.Should().Be(GrafoDependenciaConjuntaErrorCodes.GrafoConjuntoComCiclo);
    }

    [Fact(DisplayName = "Ciclo só de derivação (D1↔D2) é recusado — o validador conjunto pega além do §2")]
    public void CicloDeDerivacao_Recusado()
    {
        ConfiguracaoDerivacaoDado d1 = Derivado("D1", "D2");
        ConfiguracaoDerivacaoDado d2 = Derivado("D2", "D1");

        Result<GrafoDependenciaConjunta> resultado = Construir(derivacoes: [d1, d2]);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(GrafoDependenciaConjuntaErrorCodes.GrafoConjuntoComCiclo);
    }

    [Fact(DisplayName = "Citação a dado inexistente não impede a construção")]
    public void CitacaoADadoInexistente_NaoImpedeConstrucao()
    {
        // Exigência gatilhada por um dado que o processo não coleta nem deriva: sem nó de dado, sem
        // aresta de gatilho. A recusa por dependência não declarada é do congelamento (§7).
        DocumentoExigido exigencia = ExigenciaGatilhadaPor("DADO_FANTASMA");

        Result<GrafoDependenciaConjunta> resultado = Construir(exigencias: [exigencia]);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Dependencias.Should().NotContain(a => a.Motivo == MotivoDaDependencia.CondicionaExigencia);
    }

    private static FormularioProcesso InscricaoComSecaoDeCotasCondicionada() => LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.Inscricao,
    [
        PaginaDoFormulario.Criar(new PaginaEstrutura("DADOS", 0, TipoPaginaFormulario.Secao, null), "Dados", null, null).Value!,
        PaginaDoFormulario.Criar(new PaginaEstrutura("COTAS", 1, TipoPaginaFormulario.Secao, null), "Cotas", null, null, Cita("EGRESSO")).Value!,
        PaginaDoFormulario.Criar(new PaginaEstrutura("REVISAO", 2, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite), "Revisão", null, null).Value!,
    ]);

    [Fact(DisplayName = "Seção com exibição é nó do grafo: o dado citado vem antes dela, e ela antes dos seus campos")]
    public void SecaoCondicional_EntraNoGrafo()
    {
        FormularioProcesso inscricao = InscricaoComSecaoDeCotasCondicionada();

        GrafoDependenciaConjunta grafo = Construir(
            [NoFormulario(inscricao, "EGRESSO", 0, "DADOS"), NoFormulario(inscricao, "CONCORRER_EP", 1, "COTAS")],
            formularios: [inscricao]).Value!;

        grafo.Dependencias.Should().Contain(a => a.Motivo == MotivoDaDependencia.CondicionaExibicao
            && a.Origem == new ParteDaConfiguracao(TipoDeParteDaConfiguracao.Dado, "EGRESSO") && a.Destino == new ParteDaConfiguracao(TipoDeParteDaConfiguracao.Secao, "INSCRICAO/COTAS"));
        Posicao(grafo, TipoDeParteDaConfiguracao.Dado, "EGRESSO").Should().BeLessThan(Posicao(grafo, TipoDeParteDaConfiguracao.Secao, "INSCRICAO/COTAS"));
        Posicao(grafo, TipoDeParteDaConfiguracao.Secao, "INSCRICAO/COTAS").Should().BeLessThan(Posicao(grafo, TipoDeParteDaConfiguracao.Campo, "CONCORRER_EP"));
    }

    [Fact(DisplayName = "Termo com condição é nó do grafo, consumidor do dado que cita")]
    public void TermoCondicional_EntraNoGrafo()
    {
        TermoExigidoFormulario termo = TermoExigidoFormulario.Criar(
            "CONSULTA", 0,
            new VersaoTermoEscolhida(Guid.CreateVersion7(), Guid.CreateVersion7(), "TERMO_DE_TESTE", 1, new ConteudoDaVersaoDoTermo("Consulta", "Texto", "Base", new string('a', 64))),
            Cita("EGRESSO"), Obrigatoriedade.Sempre).Value!.Em(FormularioDaInscricao);

        GrafoDependenciaConjunta grafo = Construir([NoFormulario(FormularioDaInscricao, "EGRESSO", 0, "DADOS")], termos: [termo]).Value!;

        grafo.Dependencias.Should().Contain(a => a.Motivo == MotivoDaDependencia.CondicionaExibicao
            && a.Origem == new ParteDaConfiguracao(TipoDeParteDaConfiguracao.Dado, "EGRESSO") && a.Destino == new ParteDaConfiguracao(TipoDeParteDaConfiguracao.Termo, "INSCRICAO/CONSULTA"));
    }

    [Fact(DisplayName = "A ordem de coleta segue o código do formulário antes da ordem: formulários com a mesma ordem não se intercalam")]
    public void OrdemPeloCodigoDoFormulario_NaoIntercala()
    {
        GrafoDependenciaConjunta grafo = Construir(
        [
            NoFormulario(FormularioDaHabilitacao, "COMPROVANTE", 0, "DADOS"),
            NoFormulario(FormularioDaInscricao, "EGRESSO", 0, "DADOS"),
            NoFormulario(FormularioDaInscricao, "CONCORRER_EP", 1, "DADOS"),
        ]).Value!;

        Posicao(grafo, TipoDeParteDaConfiguracao.Campo, "COMPROVANTE").Should().BeLessThan(Posicao(grafo, TipoDeParteDaConfiguracao.Campo, "EGRESSO"),
            "o código HABILITACAO vem antes do código INSCRICAO, e todo campo de um formulário vem antes dos do seguinte");
        Posicao(grafo, TipoDeParteDaConfiguracao.Campo, "COMPROVANTE").Should().BeLessThan(Posicao(grafo, TipoDeParteDaConfiguracao.Campo, "CONCORRER_EP"));
    }

    [Fact(DisplayName = "Seção condicional vazia fica na posição do primeiro campo das seções seguintes")]
    public void SecaoCondicionalVazia_FicaAntesDasSecoesSeguintes()
    {
        FormularioProcesso inscricao = LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.Inscricao,
        [
            PaginaDoFormulario.Criar(new PaginaEstrutura("DADOS", 0, TipoPaginaFormulario.Secao, null), "Dados", null, null).Value!,
            PaginaDoFormulario.Criar(new PaginaEstrutura("AVISO", 1, TipoPaginaFormulario.Secao, null), "Aviso", null, null, Cita("EGRESSO")).Value!,
            PaginaDoFormulario.Criar(new PaginaEstrutura("FINAL", 2, TipoPaginaFormulario.Secao, null), "Final", null, null).Value!,
            PaginaDoFormulario.Criar(new PaginaEstrutura("REVISAO", 3, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite), "Revisão", null, null).Value!,
        ]);

        GrafoDependenciaConjunta grafo = Construir(
            [NoFormulario(inscricao, "EGRESSO", 0, "DADOS"), NoFormulario(inscricao, "CONCLUSAO", 1, "FINAL")],
            formularios: [inscricao]).Value!;

        Posicao(grafo, TipoDeParteDaConfiguracao.Secao, "INSCRICAO/AVISO").Should().BeLessThan(Posicao(grafo, TipoDeParteDaConfiguracao.Campo, "CONCLUSAO"));
    }

    [Fact(DisplayName = "Termos condicionados mantêm a ordem declarada entre si, depois dos campos")]
    public void TermosCondicionados_NaOrdemDeclarada()
    {
        VersaoTermoEscolhida versao = new(Guid.CreateVersion7(), Guid.CreateVersion7(), "TERMO_DE_TESTE", 1, new ConteudoDaVersaoDoTermo("Termo", "Texto", "Base", new string('a', 64)));
        TermoExigidoFormulario primeiro = TermoExigidoFormulario.Criar("Z_PRIMEIRO", 0, versao, Cita("EGRESSO"), Obrigatoriedade.Sempre).Value!.Em(FormularioDaInscricao);
        TermoExigidoFormulario segundo = TermoExigidoFormulario.Criar("A_SEGUNDO", 1, versao, Cita("EGRESSO"), Obrigatoriedade.Sempre).Value!.Em(FormularioDaInscricao);

        GrafoDependenciaConjunta grafo = Construir(
            [NoFormulario(FormularioDaInscricao, "EGRESSO", 0, "DADOS"), NoFormulario(FormularioDaInscricao, "ULTIMO", 1, "DADOS")],
            termos: [segundo, primeiro]).Value!;

        Posicao(grafo, TipoDeParteDaConfiguracao.Termo, "INSCRICAO/Z_PRIMEIRO").Should().BeLessThan(Posicao(grafo, TipoDeParteDaConfiguracao.Termo, "INSCRICAO/A_SEGUNDO"));
        Posicao(grafo, TipoDeParteDaConfiguracao.Campo, "ULTIMO").Should().BeLessThan(Posicao(grafo, TipoDeParteDaConfiguracao.Termo, "INSCRICAO/Z_PRIMEIRO"));
    }
    [Fact(DisplayName = "Seção condicional sem campos seguintes fica entre os campos e os termos")]
    public void SecaoSemCamposSeguintes_FicaEntreCamposETermos()
    {
        VersaoTermoEscolhida versao = new(Guid.CreateVersion7(), Guid.CreateVersion7(), "TERMO_DE_TESTE", 1, new ConteudoDaVersaoDoTermo("Termo", "Texto", "Base", new string('a', 64)));
        FormularioProcesso inscricao = InscricaoComSecaoDeCotasCondicionada();
        TermoExigidoFormulario termo = TermoExigidoFormulario.Criar("CONSULTA", 0, versao, Cita("EGRESSO"), Obrigatoriedade.Sempre).Value!.Em(inscricao);
        GrafoDependenciaConjunta grafo = Construir([NoFormulario(inscricao, "EGRESSO", 0, "DADOS")],
            formularios: [inscricao], termos: [termo]).Value!;
        Posicao(grafo, TipoDeParteDaConfiguracao.Campo, "EGRESSO").Should().BeLessThan(Posicao(grafo, TipoDeParteDaConfiguracao.Secao, "INSCRICAO/COTAS"));
        Posicao(grafo, TipoDeParteDaConfiguracao.Secao, "INSCRICAO/COTAS").Should().BeLessThan(Posicao(grafo, TipoDeParteDaConfiguracao.Termo, "INSCRICAO/CONSULTA"));
    }

    [Fact(DisplayName = "O item ligado a um formulário que não é do processo é recusado com exceção")]
    public void ItemDeFormularioForaDoProcesso_Lanca()
    {
        Func<Result<GrafoDependenciaConjunta>> construir = () => Construir([Declarado("A", 0)], formularios: [FormularioDaHabilitacao]);

        construir.Should().Throw<InvalidOperationException>();
    }

    [Fact(DisplayName = "A recusa do ciclo identifica as partes")]
    public void Ciclo_Mensagem_CitaAsPartes()
    {
        Result<GrafoDependenciaConjunta> resultado = Construir([Declarado("CAMPO_FICTICIO_ALFA", 0, "DADO_FICTICIO_BETA")], [Derivado("DADO_FICTICIO_BETA", "CAMPO_FICTICIO_ALFA")]);

        resultado.Error!.Code.Should().Be(GrafoDependenciaConjuntaErrorCodes.GrafoConjuntoComCiclo);
        resultado.Error.Message.Should().Be("As dependências entre campos, dados, exigências, seções e termos da configuração formam um ciclo: Campo do formulário CAMPO_FICTICIO_ALFA → Dado do candidato DADO_FICTICIO_BETA → Dado do candidato CAMPO_FICTICIO_ALFA → Campo do formulário CAMPO_FICTICIO_ALFA.");
    }

}
