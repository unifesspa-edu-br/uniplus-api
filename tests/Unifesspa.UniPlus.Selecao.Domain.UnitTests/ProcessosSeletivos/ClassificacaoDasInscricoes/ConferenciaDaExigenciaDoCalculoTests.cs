namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ProcessosDeTeste;

public sealed class ConferenciaDaExigenciaDoCalculoTests
{
    private static readonly Linha[] Linhas = [new("AC", 1)];
    private static readonly VagasDeclaradas UmaOpcao = OfertasDeTeste.Vagas(Linhas);
    private static readonly VagasDeclaradas DuasOpcoes = Cursos(2, Linhas, Guid.CreateVersion7(), Guid.CreateVersion7());
    private static readonly VagasDeclaradas SemOrdemDeOcupacao = OfertasDeTeste.VagasCom(Linhas, null);
    private static readonly VagasDeclaradas SemMomento =
        OfertasDeTeste.VagasCom(Linhas, OfertasDeTeste.Preenchimento(Linhas, OfertasDeTeste.NaOrdemDeclarada, momento: null));
    private static AvaliacaoDeclarada DoEnem => Avaliacao(Corte, Falta);
    private static readonly AvaliacaoDeclarada RegraSemCalculo = Avaliacao(ZeroNaVersao("v9"));
    private static readonly FaseCronograma Preliminar = FaseDoResultado(PapelDaPublicacaoPrevista.Preliminar, TipoMotivoDeDecisao.Classificacao);
    private static readonly FaseCronograma Definitivo = FaseDoResultado(PapelDaPublicacaoPrevista.Definitivo, TipoMotivoDeDecisao.Classificacao);

    [Theory(DisplayName = "O processo do ENEM, com uma ou duas opções de curso, exige o cálculo no preliminar e no definitivo")]
    [InlineData(1, PapelDaPublicacaoPrevista.Preliminar)]
    [InlineData(1, PapelDaPublicacaoPrevista.Definitivo)]
    [InlineData(2, PapelDaPublicacaoPrevista.Preliminar)]
    [InlineData(2, PapelDaPublicacaoPrevista.Definitivo)]
    public void Conferir_ProcessoDoEnem_CalculoExigido(int opcoes, PapelDaPublicacaoPrevista papel)
    {
        FaseCronograma fase = papel == PapelDaPublicacaoPrevista.Preliminar ? Preliminar : Definitivo;

        VagasDeclaradas vagas = opcoes == 1 ? UmaOpcao : DuasOpcoes;

        Exige(Conferir(DoEnem.Para(vagas), vagas, fase)).Should().BeTrue();
    }

    [Theory(DisplayName = "Resultado sem papel ou de outra decisão não exige cálculo, mesmo com a configuração incompleta")]
    [InlineData(null, TipoMotivoDeDecisao.Classificacao)]
    [InlineData(PapelDaPublicacaoPrevista.Definitivo, TipoMotivoDeDecisao.IsencaoDaTaxa)]
    public void Conferir_ItemForaDaClassificacao_SemExigencia(PapelDaPublicacaoPrevista? papel, TipoMotivoDeDecisao decisao)
    {
        Exige(Conferir(RegraSemCalculo, SemOrdemDeOcupacao, FaseDoResultado(papel, decisao))).Should().BeFalse();
    }

    [Fact(DisplayName = "Sem a ordem de ocupação a publicação é recusada, mesmo com regra sem cálculo e homologação")]
    public void Conferir_SemOrdemComRegraSemCalculo_SoARecusa()
    {
        ExigenciaDoCalculoNaPublicacao exigencia = Conferir(RegraSemCalculo, SemOrdemDeOcupacao, Preliminar, CenarioDasEntradasDaClassificacao.FaseQueHomologa());

        Recusas(exigencia).Should().Equal(PreenchimentoDasVagasErrorCodes.PreenchimentoNaoDeclarado);
    }

    [Fact(DisplayName = "Sem o momento do remanejamento a publicação é recusada, mesmo com regra sem cálculo")]
    public void Conferir_SemMomentoComRegraSemCalculo_SoARecusa()
    {
        Recusas(Conferir(RegraSemCalculo, SemMomento, Definitivo)).Should().Equal(PreenchimentoDasVagasErrorCodes.RegraDoMomentoObrigatoria);
    }

    [Fact(DisplayName = "Regra que o sistema não calcula dispensa o cálculo")]
    public void Conferir_RegraSemCalculo_NaoExige()
    {
        Exige(Conferir(RegraSemCalculo, UmaOpcao, Preliminar)).Should().BeFalse();
    }

    [Fact(DisplayName = "A homologação das inscrições dispensa o cálculo")]
    public void Conferir_ComHomologacao_NaoExige()
    {
        Exige(Conferir(DoEnem, UmaOpcao, Definitivo, CenarioDasEntradasDaClassificacao.FaseQueHomologa())).Should().BeFalse();
    }

    [Theory(DisplayName = "A classificação importada dispensa o cálculo, com uma ou duas opções de curso")]
    [InlineData(1)]
    [InlineData(2)]
    public void Conferir_Importada_NaoExige(int opcoes)
    {
        Exige(Conferir(Importada, opcoes == 1 ? UmaOpcao : DuasOpcoes, Preliminar)).Should().BeFalse();
    }

    [Fact(DisplayName = "Ordem de alocação que contradiz o momento do remanejamento é recusada, mesmo com homologação")]
    public void Conferir_AlocacaoContradizOMomento_Recusa()
    {
        ExigenciaDoCalculoNaPublicacao exigencia = Conferir(
            DoEnem.Para(DuasOpcoes), UmaOpcao, Preliminar, CenarioDasEntradasDaClassificacao.FaseQueHomologa());

        Recusas(exigencia).Should().Equal(CalculoDaClassificacaoErrorCodes.RegraSemCalculo);
    }

    [Fact(DisplayName = "A classificação importada também é recusada sem a ordem de ocupação ou sem o momento")]
    public void Conferir_ImportadaIncompleta_Recusa()
    {
        Recusas(Conferir(Importada, SemOrdemDeOcupacao, Preliminar)).Should().Equal(PreenchimentoDasVagasErrorCodes.PreenchimentoNaoDeclarado);
        Recusas(Conferir(Importada, SemMomento, Preliminar)).Should().Equal(PreenchimentoDasVagasErrorCodes.RegraDoMomentoObrigatoria);
    }

    [Fact(DisplayName = "O resultado da etapa segue a mesma regra: exige o cálculo só quando a etapa decide a classificação")]
    public void Conferir_ItemDaEtapa_ExigeSoQuandoDecide()
    {
        EtapaProcesso etapa = Etapa("NOTA_ENEM", doEnem: true);
        ProdutoDaEtapa resultado = ProdutoDaEtapa.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Definitivo);
        etapa.DefinirProdutos([resultado]).IsSuccess.Should().BeTrue();
        AvaliacaoDeclarada avaliacao = Avaliacao(Declaracao, [etapa]);

        Exige(Conferir(avaliacao, UmaOpcao, resultado.Id)).Should().BeFalse();
        etapa.DefinirTiposDeDecisao([TipoMotivoDeDecisao.Classificacao.Codigo()]).IsSuccess.Should().BeTrue();
        Exige(Conferir(avaliacao, UmaOpcao, resultado.Id)).Should().BeTrue();
    }

    [Fact(DisplayName = "Item que não está na versão publicada é erro de quem chama, nunca dispensa do cálculo")]
    public void Conferir_ItemInexistente_Interrompe()
    {
        Action conferir = () => Conferir(DoEnem, UmaOpcao, Guid.CreateVersion7(), Preliminar);

        conferir.Should().Throw<ArgumentException>().WithParameterName("produtoId");
    }

    [Fact(DisplayName = "Item que decide a classificação em versão sem classificação declarada interrompe, sem virar dispensa")]
    public void Conferir_SemClassificacaoDeclarada_Interrompe()
    {
        Action conferir = () => Conferir(new([EtapaDoEnem], [], null), SemOrdemDeOcupacao, Preliminar);

        conferir.Should().Throw<InvalidOperationException>();
    }

    private static bool Exige(ExigenciaDoCalculoNaPublicacao exigencia)
    {
        exigencia.Recusas.Should().BeEmpty();
        return exigencia.CalculoExigido;
    }

    private static IEnumerable<string> Recusas(ExigenciaDoCalculoNaPublicacao exigencia)
    {
        exigencia.CalculoExigido.Should().BeFalse();
        return exigencia.Recusas.Select(static recusa => recusa.Code);
    }

    /// <summary>Confere o item da primeira fase dada.</summary>
    private static ExigenciaDoCalculoNaPublicacao Conferir(AvaliacaoDeclarada avaliacao, VagasDeclaradas vagas, params FaseCronograma[] fases) =>
        Conferir(avaliacao, vagas, fases[0].Produtos.Single().Id, fases);

    private static ExigenciaDoCalculoNaPublicacao Conferir(AvaliacaoDeclarada avaliacao, VagasDeclaradas vagas, Guid item, params FaseCronograma[] fases) =>
        ConferenciaDaExigenciaDoCalculo.Conferir(Configuracao(avaliacao, vagas, fases), item);
}
