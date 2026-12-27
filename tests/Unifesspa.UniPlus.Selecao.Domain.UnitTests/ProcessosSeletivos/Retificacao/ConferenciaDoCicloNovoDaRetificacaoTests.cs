namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao.FaseDaRetificacaoDeTeste;

/// <summary>
/// A retificação que muda a regra ou os dados de entrada de um preliminar publicado, ainda com o ciclo aberto,
/// exige declarar o novo ciclo; o bloco pode declarar além do piso e só declara ciclo de preliminar publicado e aberto.
/// </summary>
public sealed class ConferenciaDoCicloNovoDaRetificacaoTests
{
    private const string Materia = "RESULTADO_PROVA";
    private const string OutraMateria = "RESULTADO_ANALISE";
    private static readonly DateTimeOffset UmDiaDepois = Instante.AddDays(1);

    [Fact(DisplayName = "Mudança de prazo na própria fase do preliminar publicado exige declarar o novo ciclo")]
    public void PrazoDaPropriaFase_ExigeDeclararOCiclo()
    {
        Cronograma publicado = new();

        IReadOnlyList<FieldError> resultado = publicado.Conferir(publicado.ComPrazoNovoEm(publicado.Prova), [], publicado.ItemPreliminar);

        FieldError recusa = resultado.Should().ContainSingle().Subject;
        recusa.Field.Should().BeNull("o ciclo novo é declarado no pedido, e não no documento");
        recusa.Error.Code.Should().Be(RetificacaoErrorCodes.CicloNovoNaoDeclarado);
        recusa.Error.Message.Should().Contain("do resultado preliminar 'Resultado da prova'").And.Contain("exige declarar o novo ciclo");
    }

    [Fact(DisplayName = "Mudança de prazo em fase de momento anterior ao da fase do preliminar exige declarar o novo ciclo")]
    public void PrazoDeFaseAnterior_ExigeDeclararOCiclo()
    {
        Cronograma publicado = new();

        IReadOnlyList<FieldError> resultado = publicado.Conferir(publicado.ComPrazoNovoEm(publicado.Inscricao), [], publicado.ItemPreliminar);

        resultado.Should().ContainSingle().Which.Error.Code.Should().Be(RetificacaoErrorCodes.CicloNovoNaoDeclarado);
    }

    [Fact(DisplayName = "Mudança de prazo em fase posterior à do preliminar não exige declarar o novo ciclo")]
    public void PrazoDeFasePosterior_NaoExige()
    {
        Cronograma publicado = new();

        IReadOnlyList<FieldError> resultado = publicado.Conferir(
            publicado.ComPrazoNovoEm(publicado.Resultado, publicado.Matricula), [], publicado.ItemPreliminar);

        resultado.Should().BeEmpty();
    }

    [Fact(DisplayName = "Mudar só os números da ordem, sem mudar a sequência, e os produtos da fase do preliminar não exige declarar o novo ciclo")]
    public void OrdemEProdutos_NaoExigem()
    {
        Cronograma publicado = new();
        FaseCronograma provaRenumerada = Renomeada(publicado.Prova, publicado.Prova.Codigo, 5, Preliminar(Materia), Preliminar(OutraMateria));
        FaseCronograma resultadoRenumerado = Renomeada(publicado.Resultado, publicado.Resultado.Codigo, 6);
        FaseCronograma matriculaRenumerada = Renomeada(publicado.Matricula, publicado.Matricula.Codigo, 7);

        IReadOnlyList<FieldError> resultado = publicado.Conferir(
            [publicado.Inscricao, provaRenumerada, resultadoRenumerado, matriculaRenumerada], [], publicado.ItemPreliminar);

        resultado.Should().BeEmpty();
    }

    [Fact(DisplayName = "Mover a fase do preliminar para depois de outra fase muda o momento dela e exige declarar o novo ciclo")]
    public void FaseDoPreliminarMovidaParaDepoisDeOutra_ExigeDeclararOCiclo()
    {
        Cronograma publicado = new();
        FaseCronograma provaDepois = Renomeada(publicado.Prova, publicado.Prova.Codigo, 9, Preliminar(Materia), Preliminar(OutraMateria));

        IReadOnlyList<FieldError> resultado = publicado.Conferir(
            [publicado.Inscricao, provaDepois, publicado.Resultado, publicado.Matricula], [], publicado.ItemPreliminar);

        resultado.Should().ContainSingle().Which.Error.Code.Should().Be(RetificacaoErrorCodes.CicloNovoNaoDeclarado);
    }

    [Fact(DisplayName = "Trocar o código da fase do preliminar exige declarar o novo ciclo")]
    public void CodigoDaFaseDoPreliminar_ExigeDeclararOCiclo()
    {
        Cronograma publicado = new();
        FaseCronograma provaComOutroCodigo = Renomeada(publicado.Prova, "PROVA_OBJETIVA", publicado.Prova.Ordem, Preliminar(Materia));

        IReadOnlyList<FieldError> resultado = publicado.Conferir(
            [publicado.Inscricao, provaComOutroCodigo, publicado.Resultado, publicado.Matricula], [], publicado.ItemPreliminar);

        resultado.Should().ContainSingle().Which.Error.Code.Should().Be(RetificacaoErrorCodes.CicloNovoNaoDeclarado);
    }

    [Fact(DisplayName = "Declarar o ciclo de um preliminar publicado e aberto fora do piso é aceito e sai nos ciclos refeitos")]
    public void DeclararAlemDoPiso_EAceito()
    {
        Cronograma publicado = new();

        IReadOnlyList<FieldError> resultado = publicado.Conferir(publicado.Fases, [publicado.CicloPreliminar()], publicado.ItemPreliminar);

        resultado.Should().BeEmpty();
    }

    [Fact(DisplayName = "Declarar o ciclo que o piso exige não recusa e sai nos ciclos refeitos")]
    public void DeclararOPiso_Passa()
    {
        Cronograma publicado = new();

        IReadOnlyList<FieldError> resultado = publicado.Conferir(
            publicado.ComPrazoNovoEm(publicado.Prova), [publicado.CicloPreliminar()], publicado.ItemPreliminar);

        resultado.Should().BeEmpty();
    }

    [Fact(DisplayName = "Declarar o ciclo de um preliminar que não foi publicado é recusado")]
    public void DeclararPreliminarNaoPublicado_ERecusado()
    {
        Cronograma publicado = new();

        IReadOnlyList<FieldError> resultado = publicado.Conferir(publicado.Fases, [publicado.CicloPreliminar()]);

        FieldError recusa = resultado.Should().ContainSingle().Subject;
        recusa.Field.Should().Be("ciclosNovos[0]");
        recusa.Error.Code.Should().Be(RetificacaoErrorCodes.CicloNovoDeItemSemPreliminarAberto);
    }

    [Fact(DisplayName = "Com o definitivo já publicado a mudança não exige novo ciclo, e declarar o ciclo é recusado")]
    public void CicloFechado_NaoExigeERecusaDeclarar()
    {
        Cronograma publicado = new();
        FaseCronograma[] novas = publicado.ComPrazoNovoEm(publicado.Prova);

        IReadOnlyList<FieldError> semDeclarar = publicado.Conferir(novas, [], publicado.ItemPreliminar, publicado.ItemDefinitivo);
        IReadOnlyList<FieldError> declarado = publicado.Conferir(novas, [publicado.CicloPreliminar()], publicado.ItemPreliminar, publicado.ItemDefinitivo);

        semDeclarar.Should().BeEmpty();
        declarado.Should().ContainSingle().Which.Error.Code.Should().Be(RetificacaoErrorCodes.CicloNovoDeItemSemPreliminarAberto);
    }

    [Fact(DisplayName = "Preliminar publicado sem definitivo no cronograma segue elegível: a mudança exige declarar e declarar é aceito")]
    public void PreliminarSemDefinitivoNoCronograma_SegueElegivel()
    {
        ProdutoDaFase preliminar = Preliminar(Materia);
        FaseCronograma prova = Fase(2, "PROVA", produtos: [preliminar]);
        IdentidadeDoItemDoEdital item = Item(prova, preliminar);
        FaseCronograma[] novas = [ComJanela(prova, UmDiaDepois, UmDiaDepois.AddDays(8))];

        IReadOnlyList<FieldError> semDeclarar = ConferenciaDoCicloNovoDaRetificacao.Conferir([prova], [], novas, [], CiclosNovosDeclarados.Nenhum, Dados(Iniciadas(), item), NomesDaVersaoPublicada);
        IReadOnlyList<FieldError> declarado = ConferenciaDoCicloNovoDaRetificacao.Conferir([prova], [], novas, [], Declarados(CicloDaFase(0, prova, preliminar)), Dados(Iniciadas(), item), NomesDaVersaoPublicada);

        semDeclarar.Should().ContainSingle().Which.Error.Code.Should().Be(RetificacaoErrorCodes.CicloNovoNaoDeclarado);
        declarado.Should().BeEmpty();
    }

    [Fact(DisplayName = "Declarar item que não existe na versão publicada é recusado")]
    public void DeclararItemInexistente_ERecusado()
    {
        Cronograma publicado = new();
        FaseCronograma foraDoCronograma = Fase(8, "OUTRA", produtos: [Preliminar(Materia)]);
        CicloNovoDeclarado inexistente = CicloDaFase(0, foraDoCronograma, foraDoCronograma.Produtos.Single());

        IReadOnlyList<FieldError> resultado = publicado.Conferir(publicado.Fases, [inexistente], publicado.ItemPreliminar);

        resultado.Should().ContainSingle().Which.Error.Code.Should().Be(RetificacaoErrorCodes.CicloNovoDeItemSemPreliminarAberto);
    }

    [Fact(DisplayName = "Preliminar de etapa com o peso da etapa alterado exige declarar o novo ciclo")]
    public void PesoDaEtapaDoPreliminar_ExigeDeclararOCiclo()
    {
        Guid etapaId = Guid.CreateVersion7();
        EtapaProcesso publicada = EtapaDaProva(etapaId, peso: 1m);
        EtapaProcesso nova = EtapaDaProva(etapaId, peso: 2m);
        FaseCronograma prova = Fase(1, "PROVA");
        IdentidadeDoItemDoEdital item = PreliminarDaEtapa(publicada);

        IReadOnlyList<FieldError> recusado = ConferenciaDoCicloNovoDaRetificacao.Conferir([prova], [publicada], [prova], [nova], CiclosNovosDeclarados.Nenhum, Dados(Iniciadas(), item), NomesDaVersaoPublicada);
        IReadOnlyList<FieldError> declarado = ConferenciaDoCicloNovoDaRetificacao.Conferir([prova], [publicada], [prova], [nova], Declarados(CicloDaEtapa(0, publicada, PreliminarDaEtapaPublicada(publicada))), Dados(Iniciadas(), item), NomesDaVersaoPublicada);

        recusado.Should().ContainSingle().Which.Field.Should().BeNull();
        declarado.Should().BeEmpty();
    }

    [Fact(DisplayName = "Trocar só o procedimento de recurso da etapa do preliminar exige declarar o novo ciclo")]
    public void ProcedimentoDeRecursoDaEtapaDoPreliminar_ExigeDeclararOCiclo()
    {
        Guid etapaId = Guid.CreateVersion7();
        EtapaProcesso publicada = EtapaDaProvaComProcedimento(etapaId, RegraDeProcedimentoDoRecurso.Recalculo.Codigo());
        EtapaProcesso nova = EtapaDaProvaComProcedimento(etapaId, RegraDeProcedimentoDoRecurso.Recorrecao.Codigo());
        FaseCronograma prova = Fase(1, "PROVA");
        IdentidadeDoItemDoEdital item = PreliminarDaEtapa(publicada);

        IReadOnlyList<FieldError> trocado = ConferenciaDoCicloNovoDaRetificacao.Conferir([prova], [publicada], [prova], [nova], CiclosNovosDeclarados.Nenhum, Dados(Iniciadas(), item), NomesDaVersaoPublicada);
        IReadOnlyList<FieldError> mantido = ConferenciaDoCicloNovoDaRetificacao.Conferir(
            [prova], [publicada], [prova], [EtapaDaProvaComProcedimento(etapaId, RegraDeProcedimentoDoRecurso.Recalculo.Codigo())], CiclosNovosDeclarados.Nenhum, Dados(Iniciadas(), item), NomesDaVersaoPublicada);

        trocado.Should().ContainSingle().Which.Error.Code.Should().Be(RetificacaoErrorCodes.CicloNovoNaoDeclarado);
        mantido.Should().BeEmpty();
    }

    [Fact(DisplayName = "Trocar só o procedimento de recurso da fase do preliminar exige declarar o novo ciclo")]
    public void ProcedimentoDeRecursoDaFaseDoPreliminar_ExigeDeclararOCiclo()
    {
        ProdutoDaFase preliminar = Preliminar(Materia);
        FaseCronograma fase = Fase(1, "PROVA", produtos: [preliminar]);
        FaseCronograma publicada = FaseComProcedimento(fase, RegraDeProcedimentoDoRecurso.Recalculo.Codigo());
        FaseCronograma nova = FaseComProcedimento(fase, RegraDeProcedimentoDoRecurso.Recorrecao.Codigo());
        DadosDaExecucao dados = Dados(Iniciadas(), Item(publicada, preliminar));

        IReadOnlyList<FieldError> recusado = ConferenciaDoCicloNovoDaRetificacao.Conferir([publicada], [], [nova], [], CiclosNovosDeclarados.Nenhum, dados, NomesDaVersaoPublicada);
        IReadOnlyList<FieldError> declarado = ConferenciaDoCicloNovoDaRetificacao.Conferir([publicada], [], [nova], [], Declarados(CicloDaFase(0, publicada, preliminar)), dados, NomesDaVersaoPublicada);
        FaseCronograma mesma = FaseComProcedimento(fase, RegraDeProcedimentoDoRecurso.Recalculo.Codigo());
        IReadOnlyList<FieldError> mantido = ConferenciaDoCicloNovoDaRetificacao.Conferir([publicada], [], [mesma], [], CiclosNovosDeclarados.Nenhum, dados, NomesDaVersaoPublicada);

        recusado.Should().ContainSingle().Which.Error.Code.Should().Be(RetificacaoErrorCodes.CicloNovoNaoDeclarado);
        declarado.Should().BeEmpty();
        mantido.Should().BeEmpty();
    }

    [Fact(DisplayName = "Preliminar de etapa com mudança numa fase de momento anterior à fase da etapa exige declarar o novo ciclo")]
    public void FaseAnteriorAFaseDaEtapa_ExigeDeclararOCiclo()
    {
        EtapaProcesso etapa = EtapaDaProva(Guid.CreateVersion7(), peso: 1m);
        FaseCronograma inscricao = Fase(1, "INSCRICAO");
        FaseCronograma prova = Fase(2, "PROVA");
        FaseCronograma[] novas = [ComJanela(inscricao, UmDiaDepois, UmDiaDepois.AddDays(8)), prova];
        DadosDaExecucao dados = Dados(Iniciadas(), PreliminarDaEtapa(etapa));

        IReadOnlyList<FieldError> resultado = ConferenciaDoCicloNovoDaRetificacao.Conferir([inscricao, prova], [etapa], novas, [etapa], CiclosNovosDeclarados.Nenhum, dados, NomesDaVersaoPublicada);

        resultado.Should().ContainSingle().Which.Error.Code.Should().Be(RetificacaoErrorCodes.CicloNovoNaoDeclarado);
    }

    [Fact(DisplayName = "A mudança na própria fase da etapa do preliminar exige declarar o novo ciclo")]
    public void FaseDaEtapa_ExigeDeclararOCiclo()
    {
        EtapaProcesso etapa = EtapaDaProva(Guid.CreateVersion7(), peso: 1m);
        FaseCronograma prova = Fase(1, "PROVA");
        FaseCronograma[] novas = [ComJanela(prova, UmDiaDepois, UmDiaDepois.AddDays(8))];
        DadosDaExecucao dados = Dados(Iniciadas(), PreliminarDaEtapa(etapa));

        IReadOnlyList<FieldError> resultado = ConferenciaDoCicloNovoDaRetificacao.Conferir([prova], [etapa], novas, [etapa], CiclosNovosDeclarados.Nenhum, dados, NomesDaVersaoPublicada);

        resultado.Should().ContainSingle().Which.Error.Code.Should().Be(RetificacaoErrorCodes.CicloNovoNaoDeclarado);
    }

    [Fact(DisplayName = "Mudança em fase de mesmo momento que a do preliminar não exige declarar o novo ciclo")]
    public void FaseDeMesmoMomento_NaoExige()
    {
        ProdutoDaFase preliminar = Preliminar(Materia);
        FaseCronograma isencao = Fase(1, "ISENCAO", coletaIsencao: true);
        FaseCronograma inscricao = Fase(2, "INSCRICAO", coletaInscricao: true, noMesmoMomentoDaAnterior: true, produtos: [preliminar]);
        FaseCronograma[] novas = [ComJanela(isencao, UmDiaDepois, UmDiaDepois.AddDays(8)), inscricao];

        IReadOnlyList<FieldError> resultado = ConferenciaDoCicloNovoDaRetificacao.Conferir(
            [isencao, inscricao], [], novas, [], CiclosNovosDeclarados.Nenhum, Dados(Iniciadas(), Item(inscricao, preliminar)), NomesDaVersaoPublicada);

        resultado.Should().BeEmpty();
    }

    [Fact(DisplayName = "Fase do lugar do preliminar ausente no cronograma novo não exige declarar o ciclo aqui")]
    public void FaseDoLugarAusenteNaNova_NaoExigeAqui()
    {
        Cronograma publicado = new();

        IReadOnlyList<FieldError> resultado = publicado.Conferir(
            [publicado.Inscricao, publicado.Resultado, publicado.Matricula], [], publicado.ItemPreliminar);

        resultado.Should().BeEmpty();
    }

    private static FaseCronograma FaseComProcedimento(FaseCronograma fase, string regraDoProcedimento)
    {
        RegraRecursoFase recurso = RegraRecursoFase.Criar(
            ReferenciaRegra.De(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1", new string('c', 64)),
            ParametrosDoRecursoDeTeste.Declarados(2m, UnidadePrazo.DiasUteis), fase.Produtos.Single().Id,
            ProcedimentosDeRecurso.De([ProcedimentoDeRecursoDeclarado.De(
                TipoMotivoDeDecisao.Classificacao, null, ReferenciaRegra.De(regraDoProcedimento, "v1", new string('a', 64)))])).Value!;
        return FaseCronograma.Criar(fase.Chave,
            OrigensDoTipoDeFaseDeTeste.Da(fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, fase.AgrupaEtapas, fase.PermitePedidoDeReenvio, fase.ColetaInscricao, fase.ColetaSolicitacaoIsencao),
            new DecisoesDeCronogramaDaFase(fase.Ordem, Inicio: fase.Inicio, Fim: fase.Fim, UnidadeResponsavel: UnidadesDeTeste.Ceps),
            new PublicacoesDaFase(Produtos: [.. fase.Produtos], RegraRecurso: recurso), bancasRequeridas: []).Value!;
    }

    private static ProdutoDaEtapa PreliminarDaEtapaPublicada(EtapaProcesso etapa) =>
        etapa.Produtos.Single(static p => p.Papel == PapelDaPublicacaoPrevista.Preliminar);

    private static IdentidadeDoItemDoEdital PreliminarDaEtapa(EtapaProcesso etapa) =>
        IdentidadeDoItemDoEdital.DaEtapa(etapa, etapa.Produtos.Single(static p => p.Papel == PapelDaPublicacaoPrevista.Preliminar));

    private static EtapaProcesso EtapaDaProva(Guid id, decimal peso) =>
        EtapaComPeso(id, "Prova objetiva", peso, "PROVA", ProdutoDaEtapa.Criar(Materia, PapelDaPublicacaoPrevista.Preliminar), ProdutoDaEtapa.Criar(Materia, PapelDaPublicacaoPrevista.Definitivo));

    private static EtapaProcesso EtapaDaProvaComProcedimento(Guid id, string regraDoProcedimento)
    {
        EtapaProcesso etapa = EtapaDaProva(id, peso: 1m);
        RecursoDaEtapa recurso = RecursoDaEtapa.Criar(
            ReferenciaRegra.De(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1", new string('c', 64)),
            ParametrosDoRecursoDeTeste.Declarados(2m, UnidadePrazo.DiasUteis),
            etapa.Produtos.Single(static p => p.Papel == PapelDaPublicacaoPrevista.Preliminar).Id,
            ProcedimentosDeRecurso.De([ProcedimentoDeRecursoDeclarado.De(
                TipoMotivoDeDecisao.Classificacao, null, ReferenciaRegra.De(regraDoProcedimento, "v1", new string('a', 64)))])).Value!;
        etapa.DefinirRecursos([recurso]).IsSuccess.Should().BeTrue();

        return etapa;
    }

    /// <summary>
    /// A versão publicada: inscrição, prova (que publica o preliminar e o definitivo, e fecha o ciclo nela mesma),
    /// resultado e matrícula, em momentos crescentes.
    /// </summary>
    private sealed class Cronograma
    {
        private readonly ProdutoDaFase _preliminar = Preliminar(Materia);
        private readonly ProdutoDaFase _definitivo = Definitivo(Materia);
        private readonly ProdutoDaFase _preliminarDaSegundaMateria = Preliminar(OutraMateria);
        private readonly ProdutoDaFase _definitivoDaSegundaMateria = Definitivo(OutraMateria);

        internal Cronograma(bool comSegundaMateria = false)
        {
            Inscricao = Fase(1, "INSCRICAO");
            Prova = Fase(2, "PROVA", produtos: comSegundaMateria ? [_preliminar, _definitivo, _preliminarDaSegundaMateria, _definitivoDaSegundaMateria] : [_preliminar, _definitivo]);
            Resultado = Fase(3, "RESULTADO");
            Matricula = Fase(4, "MATRICULA");
        }

        internal FaseCronograma Inscricao { get; }

        internal FaseCronograma Prova { get; }

        internal FaseCronograma Resultado { get; }

        internal FaseCronograma Matricula { get; }

        internal FaseCronograma[] Fases => [Inscricao, Prova, Resultado, Matricula];

        internal IdentidadeDoItemDoEdital ItemPreliminar => Item(Prova, _preliminar);

        internal IdentidadeDoItemDoEdital ItemPreliminarDaSegundaMateria => Item(Prova, _preliminarDaSegundaMateria);

        internal IdentidadeDoItemDoEdital ItemDefinitivo => Item(Prova, _definitivo);

        internal IdentidadeDoItemDoEdital ItemDefinitivoDaSegundaMateria => Item(Prova, _definitivoDaSegundaMateria);

        internal CicloNovoDeclarado CicloPreliminar(int posicao = 0) => CicloDaFase(posicao, Prova, _preliminar);

        internal CicloNovoDeclarado CicloDefinitivo(int posicao = 0) => CicloDaFase(posicao, Prova, _definitivo);

        /// <summary>O cronograma novo em que só as fases dadas têm a janela trocada.</summary>
        internal FaseCronograma[] ComPrazoNovoEm(params FaseCronograma[] fases) =>
            [.. Fases.Select(fase => fases.Contains(fase) ? ComJanela(fase, UmDiaDepois, UmDiaDepois.AddDays(8)) : fase)];

        internal IReadOnlyList<FieldError> Conferir(FaseCronograma[] novas, CicloNovoDeclarado[] declarados, params IdentidadeDoItemDoEdital[] publicados) =>
            ConferenciaDoCicloNovoDaRetificacao.Conferir(
                Fases, [], novas, [], Declarados(declarados), Dados(Iniciadas(), publicados), NomesDaVersaoPublicada);
    }
}
