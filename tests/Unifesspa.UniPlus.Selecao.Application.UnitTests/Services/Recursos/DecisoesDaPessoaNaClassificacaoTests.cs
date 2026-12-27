namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class DecisoesDaPessoaNaClassificacaoTests
{
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Conhece_RecursoRestrito_ConsideraExigenciaDoCalculo(bool homologacao, bool exigido)
    {
        (ConfiguracaoPublicada configuracao, Guid item) = ConfiguracaoParaCalculo(homologacao);
        RecursoContraOResultado recurso = RecursoContraOResultado.Do(configuracao, item)!;
        DecisoesDaPessoaNaClassificacao decisoes = new(Substitute.For<IResultadoDaPessoaNaClassificacao>(), Substitute.For<IAtoDoProcessoRepository>());
        DireitoDaPessoaDeRecorrer direito = new([decisoes]);
        RecursoContraOsItensPrevistos avisos = new(Substitute.For<IPrazoDeRecursoRepository>(), null!, direito, Substitute.For<IJulgamentosDeRecurso>());

        ConferenciaDaExigenciaDoCalculo.Conferir(configuracao, item).CalculoExigido.Should().Be(exigido);
        recurso.Parametros.QuemPodeRecorrer.Should().Be(QuemPodeRecorrer.SoQuemTeveResultadoDesfavoravel);
        decisoes.Conhece(configuracao, recurso).Should().Be(exigido);
        avisos.AvisoAntesDePublicar(configuracao, item).Should().Be(exigido ? null : RecursoContraOsItensPrevistos.NinguemConseguiraRecorrer);
    }

    private static (ConfiguracaoPublicada Configuracao, Guid Item) ConfiguracaoParaCalculo(bool homologacao)
    {
        EditalComAnaliseDocumentalDeTeste edital = new();
        ConfiguracaoPublicada original = new EnvelopeCodec().Reidratar(edital.Versao).Value!.Configuracao;
        ProdutoDaFase item = ProdutoDaFase.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Preliminar);
        FaseCronograma fase = FaseDaClassificacao(item);
        FaseCronograma[] fases = homologacao
            ? [fase, original.Cronograma.CronogramaFases.Single(f => f.RegraDeHomologacao is not null)]
            : [fase];
        CronogramaDeclarado cronograma = new(original.Cronograma.Localidade, null, fases);
        return (new(cronograma, AvaliacaoParaCalculo(), VagasParaCalculo(), original.Exigencias, original.Coleta, original.DivulgacaoETaxa, null), item.Id);
    }

    private static FaseCronograma FaseDaClassificacao(ProdutoDaFase item)
    {
        RegraRecursoFase recurso = RegraRecursoFase.Criar(RegrasDoCatalogoDeTeste.PrazoContadoDaPublicacaoDoAto.Referencia(),
            ParametrosDoRecursoDeTeste.Declarados(quemPodeRecorrer: QuemPodeRecorrer.SoQuemTeveResultadoDesfavoravel.Codigo()), item.Id,
            ProcedimentosDeRecurso.De([ProcedimentoDeRecursoDeclarado.De(TipoMotivoDeDecisao.Classificacao, null, RegrasDoCatalogoDeTeste.Recorrecao.Referencia())])).Value!;
        return FaseCronograma.Reidratar(ChaveLocal.Criar("resultado").Value!, Guid.CreateVersion7(),
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "RESULTADO", OrigemDataFase.NoEdital, false, false, false, false),
            new(1, null, null, UnidadesDeTeste.Ceps), new([item], recurso, [TipoMotivoDeDecisao.Classificacao.Codigo()]), []);
    }

    private static AvaliacaoDeclarada AvaliacaoParaCalculo()
    {
        EtapaProcesso etapa = EtapaProcesso.Criar(ChaveLocal.Criar("enem").Value!,
            new("ENEM", CaraterEtapa.Classificatoria, TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "NOTA_ENEM", "ENEM", true, true, true, false).Value!, 1, null),
            new(1m, null, null, null, null, null, null)).Value!;
        return new([etapa], [], ConfiguracaoClassificacao.Criar(DeclaracaoParaCalculo()).Value!);
    }

    private static DeclaracaoDaClassificacao DeclaracaoParaCalculo() => new()
    {
        RegraCalculo = Regra(RegraDeCalculoDaNota.MediaPonderada.Codigo()),
        RegraArredondamento = Regra(RegraDeArredondamentoDaNota.Truncar.Codigo()),
        CasasArredondamento = 2,
        RegraOrdemAlocacao = Regra(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo()),
        BaseadoEmEnem = true,
        ResolucaoPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Resolucao,
        QuadroPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Completo(),
        EscalaNotaFinal = 1000m
    };

    private static VagasDeclaradas VagasParaCalculo()
    {
        PreenchimentoDasVagas preenchimento = PreenchimentoDasVagas.Criar(Regra(RegraDeOcupacaoDasVagas.NaOrdemDeclarada.Codigo()),
            Regra(RegraDoQuadroDeRemanejamento.DoCadastroDasModalidades.Codigo()), Regra(RegraDoMomentoDoRemanejamento.NaHora.Codigo()),
            new([new(0, "AC")], true, [new(0, "AC", [], true)], true));
        return new([], new(1, false), false, null, null, null, preenchimento);
    }

    private static ReferenciaRegra Regra(string codigo) => ReferenciaRegra.De(codigo, "v1", new string('a', 64));

    [Theory]
    [InlineData(false, SentidoDoMotivo.Favoravel)]
    [InlineData(false, SentidoDoMotivo.Desfavoravel)]
    [InlineData(true, SentidoDoMotivo.Favoravel)]
    [InlineData(true, SentidoDoMotivo.Desfavoravel)]
    public async Task Obter_ComCalculo_UsaOSentidoGravado(bool homologacao, SentidoDoMotivo sentido)
    {
        CenarioDoRecurso cenario = new(comHomologacao: homologacao);
        ResultadoRecorrivel resultado = await cenario.ResultadoAsync();
        ResultadoDaPessoaNoCurso curso = new(1, Guid.NewGuid(), SituacaoNoCurso.Eliminada, null);
        cenario.Calculo.ObterAsync(default, default, default, default)
            .ReturnsForAnyArgs(new ResultadoDaPessoaNaClassificacao(Guid.NewGuid(), [curso], null, sentido));

        ParticipacaoNoResultado participacao = await Decisoes(cenario, resultado).ObterAsync(resultado, cenario.Inscricao, CancellationToken.None);

        participacao.Decisoes.Should().ContainSingle().Which.Desfavoravel.Should().Be(sentido == SentidoDoMotivo.Desfavoravel);
        DireitoDeRecorrer.Conferir(QuemPodeRecorrer.SoQuemTeveResultadoDesfavoravel, participacao).IsSuccess
            .Should().Be(sentido == SentidoDoMotivo.Desfavoravel);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Obter_ForaDoCalculo_NaoParticipou(bool homologacao)
    {
        CenarioDoRecurso cenario = new(comHomologacao: homologacao);
        ResultadoRecorrivel resultado = await cenario.ResultadoAsync();
        cenario.Calculo.ObterAsync(default, default, default, default)
            .ReturnsForAnyArgs(new ResultadoDaPessoaNaClassificacao(Guid.NewGuid(), [], null, null));

        ParticipacaoNoResultado participacao = await Decisoes(cenario, resultado).ObterAsync(resultado, cenario.Inscricao, CancellationToken.None);

        DireitoDeRecorrer.Conferir(QuemPodeRecorrer.CadaUmContraOProprioResultado, participacao).Error!.Code
            .Should().Be(RecursoErrorCodes.NaoParticipouDoResultado);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Obter_SemCalculo_PreservaParticipacaoAnterior(bool homologacao)
    {
        CenarioDoRecurso cenario = new(comHomologacao: homologacao);
        ResultadoRecorrivel resultado = await cenario.ResultadoAsync();

        ParticipacaoNoResultado participacao = await Decisoes(cenario, resultado).ObterAsync(resultado, cenario.Inscricao, CancellationToken.None);

        participacao.Conhecida.Should().Be(!homologacao);
        if (!homologacao)
        {
            participacao.Decisoes.Should().ContainSingle().Which.Desfavoravel.Should().BeNull();
        }

        DireitoDeRecorrer.Conferir(QuemPodeRecorrer.SoQuemTeveResultadoDesfavoravel, participacao).Error!.Code
            .Should().Be(RecursoErrorCodes.ResultadoAindaNaoDisponivel);
    }

    [Fact]
    public async Task Obter_ComCorrecoes_ConsultaOUltimoAto()
    {
        CenarioDoRecurso cenario = new();
        ResultadoRecorrivel resultado = await cenario.ResultadoAsync();
        AtoDoProcesso primeira = Corrigir(resultado.Ato);
        AtoDoProcesso ultima = Corrigir(primeira);
        IAtoDoProcessoRepository atos = Substitute.For<IAtoDoProcessoRepository>();
        atos.ListarDoProcessoAsync(CenarioDoRecurso.ProcessoId, Arg.Any<CancellationToken>()).Returns([resultado.Ato, primeira, ultima]);

        await new DecisoesDaPessoaNaClassificacao(cenario.Calculo, atos).ObterAsync(resultado, cenario.Inscricao, CancellationToken.None);

        await cenario.Calculo.Received(1).ObterAsync(CenarioDoRecurso.ProcessoId, ultima.Id, cenario.Inscricao.Id, Arg.Any<CancellationToken>());
    }

    private static AtoDoProcesso Corrigir(AtoDoProcesso ato) => AtoDoProcesso.Registrar(
        new NovoAtoDoProcesso(Guid.CreateVersion7(), ato.ProcessoSeletivoId, ato.TipoCodigo, "Resultado", null,
            new DateOnly(2027, 1, 26), "Responsável", "uni", "processo", Guid.CreateVersion7(), [], null, ato.Id, "Correção"),
        CenarioDoRecurso.PublicadoEm.AddDays(1)).Value!;

    private static DecisoesDaPessoaNaClassificacao Decisoes(CenarioDoRecurso cenario, ResultadoRecorrivel resultado)
    {
        IAtoDoProcessoRepository atos = Substitute.For<IAtoDoProcessoRepository>();
        atos.ListarDoProcessoAsync(CenarioDoRecurso.ProcessoId, Arg.Any<CancellationToken>()).Returns([resultado.Ato]);
        return new(cenario.Calculo, atos);
    }
}
