namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ConferenciaDoEncaminhamentoPelaUnidadeTests
{
    private static readonly Guid Banca = Guid.CreateVersion7();
    private static readonly Guid Outra = Guid.CreateVersion7();
    private static readonly Guid Versao = Guid.CreateVersion7();

    [Fact]
    public void Encaminhar_Escolhida_DevolveDestino()
    {
        RecursoDeChamadaParaAUnidade recurso = new(DecisaoDoEncaminhamentoDaChamada.Escolhida(Banca, Versao), null, null);
        ConferenciaDoEncaminhamentoPelaUnidade.Encaminhar(recurso).Value.Should().Be(new DestinoDoRecurso(Banca, Versao));
    }

    [Theory]
    [InlineData("UnidadeEscolheABanca", "manual")]
    [InlineData("DestinoNaoDefinido", "destino")]
    [InlineData("SemBancaApta", "sem")]
    [InlineData("QuemAvaliouDesconhecido", "sem")]
    [InlineData("ConvocacaoNaoEncontrada", "sem")]
    [InlineData("AnaliseNaoIdentificada", "sem")]
    [InlineData("BancasMudaram", "conflito")]
    public void Encaminhar_SituacaoSemEscolha_DevolveRecusa(string situacao, string esperado)
    {
        DomainError erro = esperado switch
        {
            "manual" => JulgamentoDeRecursoErrors.AnaliseManual(),
            "destino" => JulgamentoDeRecursoErrors.DestinoNaoDefinido(),
            "conflito" => GravacaoDoJulgamento.Conflito(),
            _ => JulgamentoDeRecursoErrors.SemBancaApta(),
        };
        ConferenciaDoEncaminhamentoPelaUnidade.Encaminhar(SemLeitura(Enum.Parse<SituacaoDoEncaminhamentoDaChamada>(situacao))).Error.Should().Be(erro);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void EncaminharForaDeChamada_SemDestino_DevolveRecusa(int quantidade, bool encerrada)
    {
        Guid[] possiveis = [.. new[] { Banca, Outra }.Take(quantidade)];
        HashSet<Guid> encerradas = encerrada ? [Banca] : [];
        DomainError erro = quantidade > 1 ? JulgamentoDeRecursoErrors.DestinoNaoDefinido() : JulgamentoDeRecursoErrors.SemBancaApta();
        ConferenciaDoEncaminhamentoPelaUnidade.EncaminharForaDeChamada(possiveis, encerradas, Versao).Error.Should().Be(erro);
    }

    [Fact]
    public void EncaminharForaDeChamada_UmaAberta_DevolveDestino() =>
        ConferenciaDoEncaminhamentoPelaUnidade.EncaminharForaDeChamada([Banca], new HashSet<Guid>(), Versao)
            .Value.Should().Be(new DestinoDoRecurso(Banca, Versao));

    [Fact]
    public void Indicar_Escolhida_RecusaAnaliseAutomatica()
    {
        RecursoDeChamadaParaAUnidade recurso = new(DecisaoDoEncaminhamentoDaChamada.Escolhida(Banca, Versao), null, null);
        ConferenciaDoEncaminhamentoPelaUnidade.Indicar(recurso, Banca, new HashSet<Guid>()).Error
            .Should().Be(JulgamentoDeRecursoErrors.AnaliseAutomatica());
    }

    [Fact]
    public void Indicar_BancasMudaram_DevolveConflito() =>
        ConferenciaDoEncaminhamentoPelaUnidade.Indicar(SemLeitura(SituacaoDoEncaminhamentoDaChamada.BancasMudaram), Banca, new HashSet<Guid>())
            .Error.Should().Be(GravacaoDoJulgamento.Conflito());

    [Fact]
    public void Indicar_ImpedidaEEncerrada_AcumulaRecusasNaOrdem()
    {
        Result<DestinoDoRecurso> resultado = ConferenciaDoEncaminhamentoPelaUnidade.Indicar(
            Recurso(true, null, null, impedida: true), Banca, new HashSet<Guid> { Banca });
        resultado.Errors.Should().Equal(new FieldError("bancaId", JulgamentoDeRecursoErrors.BancaEncerrada()),
            new FieldError("bancaId", JulgamentoDeRecursoErrors.BancaNaoApta()));
    }

    [Fact]
    public void Indicar_SomenteEncerrada_RecusaSomenteEncerramento()
    {
        Result<DestinoDoRecurso> resultado = ConferenciaDoEncaminhamentoPelaUnidade.Indicar(Recurso(true, null, null), Banca, new HashSet<Guid> { Banca });
        resultado.Errors.Should().Equal(new FieldError("bancaId", JulgamentoDeRecursoErrors.BancaEncerrada()));
    }

    [Theory]
    [InlineData(BancaQueJulgaORecurso.PropriaBanca, true, true)]
    [InlineData(BancaQueJulgaORecurso.PropriaBanca, false, false)]
    [InlineData(BancaQueJulgaORecurso.OutraBancaDaAnalise, true, false)]
    [InlineData(BancaQueJulgaORecurso.OutraBancaDaAnalise, false, true)]
    [InlineData(null, true, false)]
    [InlineData(null, false, true)]
    public void Indicar_ParecerConhecido_RespeitaEdital(BancaQueJulgaORecurso? declaracao, bool propria, bool aceita)
    {
        ParecerDaDecisaoContestada parecer = ParecerDaDecisaoContestada.Conhecido(
            new UltimoParecer(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Banca, DateTimeOffset.UnixEpoch));
        Result<DestinoDoRecurso> resultado = ConferenciaDoEncaminhamentoPelaUnidade.Indicar(
            Recurso(false, declaracao, parecer), propria ? Banca : Outra, new HashSet<Guid>());
        resultado.IsSuccess.Should().Be(aceita);
        if (aceita) { resultado.Value.Should().Be(new DestinoDoRecurso(propria ? Banca : Outra, Versao)); }
        else { resultado.Error.Should().Be(JulgamentoDeRecursoErrors.BancaNaoApta()); }
    }

    [Fact]
    public void Indicar_DedicadaImpedida_Recusa() =>
        ConferenciaDoEncaminhamentoPelaUnidade.Indicar(Recurso(true, null, null, impedida: true), Banca, new HashSet<Guid>())
            .Error.Should().Be(JulgamentoDeRecursoErrors.BancaNaoApta());

    [Fact]
    public void Indicar_DedicadaComParecerNulo_DevolveDestino() =>
        ConferenciaDoEncaminhamentoPelaUnidade.Indicar(Recurso(true, null, null), Banca, new HashSet<Guid>())
            .Value.Should().Be(new DestinoDoRecurso(Banca, Versao));

    [Fact]
    public void Indicar_BancaForaDasQueAtendem_Recusa() =>
        ConferenciaDoEncaminhamentoPelaUnidade.Indicar(Recurso(true, null, null), Guid.CreateVersion7(), new HashSet<Guid>())
            .Error.Should().Be(JulgamentoDeRecursoErrors.BancaNaoApta());

    [Fact]
    public void Indicar_ComposicaoNaoPronta_Recusa()
    {
        RecursoDeChamadaParaAUnidade recurso = Recurso(true, null, null);
        recurso = recurso with { Aptidao = new([new(Banca, false, false, false)], null) };
        ConferenciaDoEncaminhamentoPelaUnidade.Indicar(recurso, Banca, new HashSet<Guid>())
            .Error.Should().Be(JulgamentoDeRecursoErrors.BancaNaoApta());
    }

    [Fact]
    public void Indicar_SemParecerComVariasBancas_Recusa() =>
        ConferenciaDoEncaminhamentoPelaUnidade.Indicar(Recurso(false, null, ParecerDaDecisaoContestada.SemParecer), Banca, new HashSet<Guid>())
            .Error.Should().Be(JulgamentoDeRecursoErrors.BancaNaoApta());

    [Fact]
    public void IndicarForaDeChamada_UmaAberta_RecusaAnaliseAutomatica() =>
        ConferenciaDoEncaminhamentoPelaUnidade.IndicarForaDeChamada([Banca], Outra, new HashSet<Guid>())
            .Error.Should().Be(JulgamentoDeRecursoErrors.AnaliseAutomatica());

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IndicarForaDeChamada_SemEscolhaAutomatica_RecusaAptidao(bool encerrada)
    {
        HashSet<Guid> encerradas = encerrada ? [Banca] : [];
        Result<DestinoDoRecurso> resultado = ConferenciaDoEncaminhamentoPelaUnidade.IndicarForaDeChamada([Banca, Outra], Banca, encerradas);
        FieldError[] esperados = encerrada
            ? [new("bancaId", JulgamentoDeRecursoErrors.BancaEncerrada()), new("bancaId", JulgamentoDeRecursoErrors.BancaNaoApta())]
            : [new("bancaId", JulgamentoDeRecursoErrors.BancaNaoApta())];
        resultado.Errors.Should().Equal(esperados);
    }

    private static RecursoDeChamadaParaAUnidade SemLeitura(SituacaoDoEncaminhamentoDaChamada situacao) =>
        new(DecisaoDoEncaminhamentoDaChamada.Aguarda(situacao), null, null);

    [Fact(DisplayName = "Banca de outra análise recebe a mesma recusa aberta ou encerrada")]
    public void Indicar_BancaDesconhecida_NaoRevelaEncerramento()
    {
        Guid desconhecida = Guid.NewGuid();
        RecursoDeChamadaParaAUnidade recurso = Recurso(true, null, null);
        Result<DestinoDoRecurso> aberta = ConferenciaDoEncaminhamentoPelaUnidade.Indicar(recurso, desconhecida, new HashSet<Guid>());
        Result<DestinoDoRecurso> encerrada = ConferenciaDoEncaminhamentoPelaUnidade.Indicar(recurso, desconhecida, new HashSet<Guid> { desconhecida });
        aberta.Errors.Should().Equal(new FieldError("bancaId", JulgamentoDeRecursoErrors.BancaNaoApta()));
        encerrada.Errors.Should().Equal(aberta.Errors);
    }

    [Fact(DisplayName = "Banca fora das possíveis recebe a mesma recusa aberta ou encerrada")]
    public void IndicarForaDeChamada_BancaDesconhecida_NaoRevelaEncerramento()
    {
        Guid desconhecida = Guid.NewGuid();
        Result<DestinoDoRecurso> aberta = ConferenciaDoEncaminhamentoPelaUnidade.IndicarForaDeChamada([Banca, Outra], desconhecida, new HashSet<Guid>());
        Result<DestinoDoRecurso> encerrada = ConferenciaDoEncaminhamentoPelaUnidade.IndicarForaDeChamada([Banca, Outra], desconhecida, new HashSet<Guid> { desconhecida });
        aberta.Errors.Should().Equal(new FieldError("bancaId", JulgamentoDeRecursoErrors.BancaNaoApta()));
        encerrada.Errors.Should().Equal(aberta.Errors);
    }

    private static RecursoDeChamadaParaAUnidade Recurso(bool dedicada, BancaQueJulgaORecurso? declaracao,
        ParecerDaDecisaoContestada? parecer, bool impedida = false)
    {
        BancaDeclarada primeira = new(0, 1, dedicada ? TiposDeBancaCopiadosDeTeste.DeRecursos()
            : TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental), BancasDeTeste.Regra())
        {
            Id = Banca,
            BancaQueJulgaORecurso = declaracao,
        };
        BancaDeclarada segunda = primeira with { Id = Outra };
        BancasDoRecurso bancas = new(Versao, [primeira, segunda], new HashSet<Guid> { Banca, Outra }, null)
        {
            Configuracao = new HabilitacaoComRecursoDeTeste().Publicar(),
        };
        AptidaoParaOJulgamento aptidao = new([new(Banca, false, true, impedida), new(Outra, false, true, false)], parecer);
        return new(DecisaoDoEncaminhamentoDaChamada.Aguarda(SituacaoDoEncaminhamentoDaChamada.UnidadeEscolheABanca), bancas, aptidao);
    }
}
