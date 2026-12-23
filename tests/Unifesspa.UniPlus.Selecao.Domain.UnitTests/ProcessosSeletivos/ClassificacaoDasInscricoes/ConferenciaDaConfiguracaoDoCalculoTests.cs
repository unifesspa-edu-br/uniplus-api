namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static ProcessosDeTeste;

public sealed class ConferenciaDaConfiguracaoDoCalculoTests
{
    private const string SegundaOpcaoSemCalculo =
        "O sistema não calcula o que o edital declara na regra de ordem de alocação da classificação: não há cálculo para esta versão da regra em processo com duas opções de curso.";

    private const string MomentoNaoCombina =
        "O sistema não calcula o que o edital declara na regra de ordem de alocação da classificação: ela não combina com a regra do momento do remanejamento.";

    private static readonly Linha[] Linhas = [new("AC", 1)];
    private static readonly VagasDeclaradas Vagas = OfertasDeTeste.Vagas(Linhas);
    private static readonly VagasDeclaradas DuasOpcoes = new(Vagas.DistribuicaoVagas, new(2, false), false, null, null, null, Vagas.Preenchimento);
    private static readonly VagasDeclaradas DuasOpcoesAntesDoRemanejamento = Cursos(2, Linhas, Guid.CreateVersion7());
    private static readonly FaseCronograma DoResultado = Fase(PapelDaPublicacaoPrevista.Preliminar, TipoMotivoDeDecisao.Classificacao);
    private static readonly AvaliacaoDeclarada Importada = Avaliacao(ApoioDaConfiguracaoClassificacao.DeclaracaoImportada(), []);

    [Fact(DisplayName = "O processo do ENEM com uma opção de curso, no item do resultado, não tem recusa")]
    public void Conferir_ProcessoDoEnem_SemRecusa()
    {
        ConfiguracaoConferidaParaOCalculo conferida = Conferir(Avaliacao(Corte, Falta), Vagas);

        conferida.Recusas.Should().BeEmpty();
        conferida.PermiteConferirAsInscricoes.Should().BeTrue();
    }

    [Fact(DisplayName = "O processo do ENEM com duas opções de curso não tem recusa quando a 2ª opção vem antes do remanejamento")]
    public void Conferir_DuasOpcoesAntesDoRemanejamento_SemRecusa() =>
        Conferir(Avaliacao(Corte, Falta).Para(DuasOpcoesAntesDoRemanejamento), DuasOpcoesAntesDoRemanejamento).Recusas.Should().BeEmpty();

    [Fact(DisplayName = "A regra do momento que contradiz a ordem de alocação é recusada, com qualquer número de opções, e impede conferir as inscrições")]
    public void Conferir_MomentoQueNaoCombina_Recusa()
    {
        DeclaracaoDaClassificacao segundaVersao = Declaracao with { RegraOrdemAlocacao = Regra(Declaracao.RegraOrdemAlocacao.Codigo, "v2") };

        ConfiguracaoConferidaParaOCalculo conferida = Conferir(Avaliacao(segundaVersao, [EtapaDoEnem]), Vagas);

        conferida.Recusas.Should().ContainSingle().Which.Message.Should().Be(MomentoNaoCombina);
        conferida.PermiteConferirAsInscricoes.Should().BeFalse();
    }

    [Fact(DisplayName = "A ordem de alocação que remaneja antes da 2ª opção e ainda contradiz a regra do momento sai com os dois motivos")]
    public void Conferir_RemanejamentoAntesEMomentoQueNaoCombina_OsDoisMotivos() =>
        Conferir(Avaliacao(Corte, Falta), DuasOpcoesAntesDoRemanejamento).Recusas.Select(static recusa => recusa.Message)
            .Should().Equal(MomentoNaoCombina, SegundaOpcaoSemCalculo);

    [Fact(DisplayName = "Com duas opções de curso, a versão da ordem de alocação que o cálculo não conhece é recusada uma vez só")]
    public void Conferir_DuasOpcoesComVersaoDesconhecida_RecusaUmaVez()
    {
        DeclaracaoDaClassificacao declaracao = Declaracao with { RegraOrdemAlocacao = Regra(Declaracao.RegraOrdemAlocacao.Codigo, "v9") };

        Conferir(Avaliacao(declaracao, [EtapaDoEnem]), DuasOpcoes).Recusas.Should().ContainSingle()
            .Which.Message.Should().EndWith("não há cálculo para esta versão da regra.");
    }

    [Fact(DisplayName = "Todas as causas saem juntas, na ordem: item, preenchimento, regras, opções de curso e homologação")]
    public void Conferir_VariasCausas_TodasNaOrdem()
    {
        AvaliacaoDeclarada avaliacao = Avaliacao(Declaracao with { EscalaNotaFinal = 100m, RegrasEliminacao = [Corte, ZeroNaVersao("v9")] }, [EtapaDoEnem]);
        VagasDeclaradas vagas = new(DuasOpcoes.DistribuicaoVagas, DuasOpcoes.OpcoesDeCurso, false, null, null, null, null);

        ConfiguracaoConferidaParaOCalculo conferida = Conferir(avaliacao, vagas, Guid.CreateVersion7(), DoResultado, CenarioDasEntradasDaClassificacao.FaseQueHomologa());

        conferida.Recusas.Select(static recusa => recusa.Code).Should().Equal(
            CalculoDaClassificacaoErrorCodes.ItemSemDecisaoDeClassificacao, PreenchimentoDasVagasErrorCodes.PreenchimentoNaoDeclarado,
            CalculoDaClassificacaoErrorCodes.RegraSemCalculo, CalculoDaClassificacaoErrorCodes.RegraSemCalculo, CalculoDaClassificacaoErrorCodes.RegraSemCalculo,
            CalculoDaClassificacaoErrorCodes.HomologacaoDasInscricoesSemCalculo);
        conferida.Recusas.Skip(2).Take(3).Select(static recusa => recusa.Message).Should().Equal(
            "O sistema não calcula o que o edital declara na regra de cálculo da classificação: só há cálculo quando a nota final vai até 1.000, como a do ENEM.",
            "O sistema não calcula o que o edital declara na 2ª regra de eliminação: não há cálculo para esta versão da regra.",
            SegundaOpcaoSemCalculo);
        conferida.PermiteConferirAsInscricoes.Should().BeFalse();
    }

    [Fact(DisplayName = "Com duas opções de curso e o remanejamento antes da 2ª, o cálculo é recusado e as pendências das inscrições já podem ser conferidas")]
    public void Conferir_DuasOpcoes_PermiteConferirAsInscricoes()
    {
        ConfiguracaoConferidaParaOCalculo conferida = Conferir(Avaliacao(), DuasOpcoes);

        DomainError recusa = conferida.Recusas.Should().ContainSingle().Which;
        recusa.Code.Should().Be(CalculoDaClassificacaoErrorCodes.RegraSemCalculo);
        recusa.Message.Should().Be(SegundaOpcaoSemCalculo);
        conferida.PermiteConferirAsInscricoes.Should().BeTrue();
    }

    [Fact(DisplayName = "A classificação que vem de fora é recusada só por isso: as regras de cálculo dela não são conferidas")]
    public void Conferir_ClassificacaoImportada_SoEssaCausa()
    {
        ConfiguracaoConferidaParaOCalculo conferida = Conferir(Importada, DuasOpcoes);

        conferida.Recusas.Should().ContainSingle().Which.Code.Should().Be(CalculoDaClassificacaoErrorCodes.CalculoLocalNaoPrevisto);
        conferida.PermiteConferirAsInscricoes.Should().BeFalse();
        Conferir(new([EtapaDoEnem], [], null), Vagas).Recusas.Should().ContainSingle().Which.Code.Should().Be(CalculoDaClassificacaoErrorCodes.CalculoLocalNaoPrevisto);
    }

    [Fact(DisplayName = "O preenchimento sem a regra do momento é recusado, em vez de interromper o cálculo com erro interno")]
    public void Conferir_SemRegraDoMomento_Recusa()
    {
        VagasDeclaradas semMomento = OfertasDeTeste.VagasCom(Linhas, OfertasDeTeste.Preenchimento(Linhas, OfertasDeTeste.NaOrdemDeclarada, momento: null));

        ConfiguracaoConferidaParaOCalculo conferida = Conferir(Avaliacao(), semMomento);

        conferida.Recusas.Should().ContainSingle().Which.Code.Should().Be(PreenchimentoDasVagasErrorCodes.RegraDoMomentoObrigatoria);
        conferida.PermiteConferirAsInscricoes.Should().BeFalse();
    }

    [Theory(DisplayName = "Só o resultado, preliminar ou definitivo, da fase que decide a classificação serve")]
    [InlineData(PapelDaPublicacaoPrevista.Preliminar, TipoMotivoDeDecisao.Classificacao, true)]
    [InlineData(PapelDaPublicacaoPrevista.Definitivo, TipoMotivoDeDecisao.Classificacao, true)]
    [InlineData(null, TipoMotivoDeDecisao.Classificacao, false)]
    [InlineData(PapelDaPublicacaoPrevista.Definitivo, TipoMotivoDeDecisao.IsencaoDaTaxa, false)]
    public void Conferir_ItemDaFase_SoOResultado(PapelDaPublicacaoPrevista? papel, TipoMotivoDeDecisao decisao, bool serve)
    {
        FaseCronograma fase = Fase(papel, decisao);

        Conferir(Avaliacao(), Vagas, fase.Produtos.Single().Id, fase).Recusas.Should().HaveCount(serve ? 0 : 1);
    }

    [Fact(DisplayName = "O resultado da etapa que decide a classificação também serve")]
    public void Conferir_ItemDaEtapa_Serve()
    {
        EtapaProcesso etapa = Etapa("NOTA_ENEM", doEnem: true);
        ProdutoDaEtapa resultado = ProdutoDaEtapa.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Definitivo);
        etapa.DefinirProdutos([resultado]).IsSuccess.Should().BeTrue();
        AvaliacaoDeclarada avaliacao = Avaliacao(Declaracao, [etapa]);

        Conferir(avaliacao, Vagas, resultado.Id).Recusas.Should().ContainSingle();
        etapa.DefinirTiposDeDecisao([TipoMotivoDeDecisao.Classificacao.Codigo()]).IsSuccess.Should().BeTrue();
        Conferir(avaliacao, Vagas, resultado.Id).Recusas.Should().BeEmpty();
    }

    [Fact(DisplayName = "Nenhuma mensagem mostra o código da regra, a versão ou o nome do motivo")]
    public void Conferir_Mensagens_SemCodigoInterno()
    {
        AvaliacaoDeclarada avaliacao = Avaliacao(Declaracao with { RegrasEliminacao = [ZeroNaVersao("v9")] }, [EtapaDoEnem]);

        Conferir(avaliacao, Vagas).Recusas.Should().ContainSingle().Which.Message.Should().NotContain("v9").And.NotContain("_").And.NotContain(nameof(MotivoDaFaltaDeCalculo.RegraDesconhecida));
    }

    private static RegraEliminacao ZeroNaVersao(string versao) => Eliminacao(new ParametrosEliminacaoPorZeroEmAreaDoEnem(), versao);

    private static FaseCronograma Fase(PapelDaPublicacaoPrevista? papel, TipoMotivoDeDecisao decisao) => FaseCronograma.Reidratar(
        ChaveLocal.Criar("resultado").Value!, Guid.CreateVersion7(),
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "RESULTADO", OrigemDataFase.NoEdital, agrupaEtapas: false,
            permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(1, CenarioDasEntradasDaClassificacao.Envio, CenarioDasEntradasDaClassificacao.Envio.AddDays(1), UnidadesDeTeste.Ceps),
        new PublicacoesDaFase([ProdutoDaFase.Criar("RESULTADO_CLASSIFICACAO", papel)], null, [decisao.Codigo()], null), [], null);

    private static ConfiguracaoConferidaParaOCalculo Conferir(AvaliacaoDeclarada avaliacao, VagasDeclaradas vagas) =>
        Conferir(avaliacao, vagas, DoResultado.Produtos.Single().Id, DoResultado);

    private static ConfiguracaoConferidaParaOCalculo Conferir(AvaliacaoDeclarada avaliacao, VagasDeclaradas vagas, Guid item, params FaseCronograma[] fases) =>
        ConferenciaDaConfiguracaoDoCalculo.Conferir(new(new(ConfiguracaoPublicadaDeTeste.Localidade, null, fases), avaliacao, vagas,
            new([], []), new([], [], [], [], [], [], null), new(null, null), null), item);
}
