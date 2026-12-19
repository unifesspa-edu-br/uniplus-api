namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoEnvelopeCodec;

public sealed class EnvelopeCodecQuadroDeVagasTests
{
    private const int VagasOfertadasBaseDoQuadroFixado = 40;

    [Fact(DisplayName = "O envelope descreve cada ramo só com os campos dele: o quadro fixado não tem conferência da reserva legal")]
    public void Envelope_QuadroFixado_NaoTemConferenciaDaReservaLegal()
    {
        ProcessoSeletivo processo = ProcessoComQuadroFixadoReduzido(new ParametrosReduzirDe("AC"));

        JsonObject envelope = Envelope(ExemploDeProcessoSeletivo.Canonicalizador.Canonicalizar(ExemploDeProcessoSeletivoEntrada.Entrada(processo)));

        JsonObject distribuicao = envelope["distribuicao"]!.AsArray()[0]!.AsObject();
        distribuicao["percentualDaReservaLegal"].Should().BeNull();
        distribuicao["ajusteDoQuadro"]!["$tipo"]!.GetValue<string>().Should().Be("reduzirDe");
        JsonObject vagas = envelope["vagas"]!.AsArray()[0]!.AsObject();
        vagas["conferenciaDaReservaLegal"].Should().BeNull();
        vagas["ajusteDoQuadroFixado"]!["totalDeVagasRetiradas"]!.GetValue<int>().Should().Be(4);
        vagas["totalDeVagasDoEdital"]!.GetValue<int>().Should().Be(VagasOfertadasBaseDoQuadroFixado);
    }

    [Fact(DisplayName = "A distribuição reduzida pela regra de ajuste do quadro é gravada no envelope e, relida, é aceita e volta com o mesmo quadro")]
    public void Reidratar_QuadroFixadoReduzido_VoltaIgualAoPublicado()
    {
        ProcessoSeletivo processo = ProcessoComQuadroFixadoReduzido(new ParametrosReduzirDe("AC"));
        ConfiguracaoDistribuicaoVagas publicada = processo.DistribuicaoVagas.Single();
        publicada.Quadro.TotalDeVagasDoEdital.Should().Be(VagasOfertadasBaseDoQuadroFixado);
        publicada.Quadro.QuantidadeDe("AC").Should().Be(21, "a regra de ajuste do quadro retirou da ampla as 4 vagas que passavam do total");
        ExemploDeProcessoSeletivoEntrada.Preparar(processo);
        SnapshotCanonico congelado = ExemploDeProcessoSeletivo.Canonicalizador.Canonicalizar(ExemploDeProcessoSeletivoEntrada.Entrada(processo));
        ExemploDeProcessoSeletivoEntrada.Publicar(processo);

        Result<EnvelopeReidratado> reidratado = ExemploDeProcessoSeletivo.Registro.Reidratar(ExemploDeProcessoSeletivoEntrada.VersaoDeAbertura(processo, congelado.Bytes));

        reidratado.IsSuccess.Should().BeTrue($"a distribuição reduzida tem de voltar do envelope: {reidratado.Error?.Code} {reidratado.Error?.Message}");
        ConferirQueVoltouIgual(publicada, reidratado.Value!.Configuracao.Vagas.DistribuicaoVagas.Single());
    }

    private static void ConferirQueVoltouIgual(ConfiguracaoDistribuicaoVagas publicada, ConfiguracaoDistribuicaoVagas relida)
    {
        QuadroDeVagasFixadoNoEdital quadroPublicado = publicada.Quadro.Should().BeOfType<QuadroDeVagasFixadoNoEdital>().Subject;
        QuadroDeVagasFixadoNoEdital quadroRelido = relida.Quadro.Should().BeOfType<QuadroDeVagasFixadoNoEdital>().Subject;

        quadroRelido.Vagas.Should().Equal(quadroPublicado.Vagas);
        quadroRelido.TotalDeVagasDoEdital.Should().Be(quadroPublicado.TotalDeVagasDoEdital);
        quadroRelido.VagasRetiradasNoAjuste.Should().Equal(quadroPublicado.VagasRetiradasNoAjuste);
        relida.Modalidades.Select(static m => (m.Codigo, m.QuantidadeDeclarada)).Should().Equal(publicada.Modalidades.Select(static m => (m.Codigo, m.QuantidadeDeclarada)));
    }

    [Theory(DisplayName = "Envelope com o quadro adulterado, diferente do que a declaração monta, é recusado na leitura")]
    [InlineData("vagas.0.totalDeVagasDoEdital", "41")]
    [InlineData("vagas.0.ajusteDoQuadroFixado.totalDeVagasRetiradas", "9")]
    [InlineData("vagas.0.quadro.0.quantidade", "7")]
    [InlineData("distribuicao.0.vagasOfertadasBase", "39")]
    public void Reidratar_QuadroDivergenteDaMontagem_Recusa(string caminho, string valorNovo)
    {
        ArgumentNullException.ThrowIfNull(caminho);

        ProcessoSeletivo processo = ProcessoComQuadroFixadoReduzido(new ParametrosReduzirDe("AC"));
        ExemploDeProcessoSeletivoEntrada.Preparar(processo);
        SnapshotCanonico congelado = ExemploDeProcessoSeletivo.Canonicalizador.Canonicalizar(ExemploDeProcessoSeletivoEntrada.Entrada(processo));
        ExemploDeProcessoSeletivoEntrada.Publicar(processo);
        JsonObject adulterado = Envelope(congelado);
        Mutar(adulterado, caminho, valorNovo);

        VersaoConfiguracao versao = ExemploDeProcessoSeletivoEntrada.VersaoDeAbertura(processo, PerfilCanonicoV1.Instancia.Serializar(adulterado));
        Result<EnvelopeReidratado> reidratado = ExemploDeProcessoSeletivo.Registro.Reidratar(versao);

        reidratado.IsFailure.Should().BeTrue($"'{caminho}' não bate com o quadro que a declaração monta");
        reidratado.Error!.Message.Should().Contain("o quadro congelado não é o que a declaração da oferta monta");
    }

    [Fact(DisplayName = "Envelope com quantidade negativa declarada em uma modalidade é recusado na restauração")]
    public void Reidratar_QuantidadeDeclaradaNegativa_Recusa()
    {
        ProcessoSeletivo processo = ProcessoComQuadroFixadoReduzido(new ParametrosReduzirDe("AC"));
        ExemploDeProcessoSeletivoEntrada.Preparar(processo);
        SnapshotCanonico congelado = ExemploDeProcessoSeletivo.Canonicalizador.Canonicalizar(ExemploDeProcessoSeletivoEntrada.Entrada(processo));
        ExemploDeProcessoSeletivoEntrada.Publicar(processo);
        JsonObject adulterado = Envelope(congelado);
        Mutar(adulterado, "modalidades.1.quantidadeDeclarada", "-3");

        VersaoConfiguracao versao = ExemploDeProcessoSeletivoEntrada.VersaoDeAbertura(processo, PerfilCanonicoV1.Instancia.Serializar(adulterado));
        Result<EnvelopeReidratado> reidratado = ExemploDeProcessoSeletivo.Registro.Reidratar(versao);

        reidratado.IsFailure.Should().BeTrue();
        reidratado.Error!.Code.Should().Be(DistribuicaoDeVagasErrorCodes.QuantidadeVagaNegativa);
    }

    private static ProcessoSeletivo ProcessoComQuadroFixadoReduzido(ParametrosRegraAjusteDistribuicao ajuste)
    {
        (ProcessoSeletivo processo, FaseCronograma _) = ProcessoDeInscricao("PS Quadro Fixado Reduzido");
        ConfiguracaoDistribuicaoVagas distribuicao = ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(),
            new DistribuicaoDeVagasDeclarada
            {
                VagasOfertadasBase = VagasOfertadasBaseDoQuadroFixado,
                RegraDeDistribuicao = ExemploDeProcessoSeletivo.Regra(RegraDeDistribuicaoDeVagas.Institucional.Codigo(), 'a'),
                RegraDeAjuste = ExemploDeProcessoSeletivo.Regra(RegraDeAjusteDaDistribuicaoDeVagas.AjusteDoTotalPeloArtigo11.Codigo(), 'b'),
                AjusteDoQuadro = ajuste,
                Modalidades = [ModalidadeDoQuadroFixado("AC", 25, null), ModalidadeDoQuadroFixado("IND", 10, "AC"), ModalidadeDoQuadroFixado("QUI", 9, "AC")],
            },
            new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;
        DefinirVagas(processo, distribuicao);
        Cenarios.PublicoDasEtapasDeTeste.DeclararPublicoEBancas(processo, processo.Etapas[0], substituir: true);
        return processo;
    }

    private static void DefinirVagas(ProcessoSeletivo processo, ConfiguracaoDistribuicaoVagas distribuicao)
    {
        processo.DefinirDistribuicaoVagas([distribuicao], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
        processo.DefinirPreenchimentoDasVagas(Outbox.Cascading.PreenchimentoFederalDeTeste.CriarParaOfertas(processo)).IsSuccess.Should().BeTrue();
    }

    private static ModalidadeSelecionada ModalidadeDoQuadroFixado(string codigo, int quantidade, string? origem) =>
        ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da(codigo, origem is null ? NaturezaLegalModalidade.Ampla : NaturezaLegalModalidade.AcaoAfirmativa, origem is null ? ComposicaoVagasModalidade.RestanteDasVagasOfertadas : ComposicaoVagasModalidade.RetiradaDeOutraModalidade) with { ComposicaoOrigemCodigo = origem, RegraRemanejamento = origem is null ? null : RegraRemanejamentoModalidade.Cruzado, RemanejamentoPar = origem is null ? null : (codigo == "IND" ? "QUI" : "IND"), RemanejamentoFallback = origem, BaseLegal = "Res. Unifesspa 532/2021" }, quantidade).Value!;
}
