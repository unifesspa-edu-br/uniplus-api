namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;

/// <summary>O limite de cadastros e a forma de atribuição da banca entram como declarados; cada recusa cita o valor e a banca, acumula com as demais da banca e deixa a banca de fora.</summary>
public sealed class LeituraDaDistribuicaoDasBancasTests
{
    private static readonly string Banca1 = $"{TipoDeBanca.AnaliseDeRecursos.Rotulo()} 1";
    private static readonly string Banca2 = $"{TipoDeBanca.AnaliseDeRecursos.Rotulo()} 2";

    private static FaseNoDocumento FaseCom(params BancaNoDocumento[] bancas) => Fase(0, "recurso", "RECURSO") with { Bancas = bancas };

    private static BancaNoDocumento DaFase(int posicao, decimal? limite, string? forma) =>
        Banca(posicao, $"banca_{posicao}", "ANALISE_RECURSOS", [], null) with { LimiteDeCadastrosPorAvaliador = limite, FormaDeAtribuicaoAosAvaliadores = forma };

    private static BancaNoDocumento DaEtapa(int posicao, decimal? limite, string? forma) =>
        BancaDaEtapa(posicao, $"banca_{posicao}") with { LimiteDeCadastrosPorAvaliador = limite, FormaDeAtribuicaoAosAvaliadores = forma };

    [Fact(DisplayName = "A banca da fase com limite e forma válidos entra com os dois valores")]
    public void Fase_Valida_EntraComADistribuicao()
    {
        IdentificacaoECronogramaLidos lidos = Ler(Documento(FaseCom(DaFase(0, 5m, "ESCOLHA_DO_AVALIADOR"))));

        lidos.Cronograma.CronogramaFases.Single().BancasRequeridas.Single().Should().Match<BancaRequerida>(
            banca => banca.Distribuicao.LimiteDeCadastrosPorAvaliador == 5 && banca.Distribuicao.FormaDeAtribuicaoAosAvaliadores == FormaDeAtribuicaoAosAvaliadores.EscolhaDoAvaliador);
        lidos.Origem.PartesRecusadas.Should().BeEmpty();
    }

    [Fact(DisplayName = "A banca da fase sem limite e sem forma entra sem a distribuição")]
    public void Fase_Ausente_EntraSemDistribuicao()
    {
        IdentificacaoECronogramaLidos lidos = Ler(Documento(FaseCom(DaFase(0, null, null))));

        BancaRequerida banca = lidos.Cronograma.CronogramaFases.Single().BancasRequeridas.Single();
        (banca.Distribuicao.LimiteDeCadastrosPorAvaliador, banca.Distribuicao.FormaDeAtribuicaoAosAvaliadores).Should().Be((null, null));
    }

    [Fact(DisplayName = "Na fase, limite e forma inválidos deixam a banca de fora, citam valor e banca e apontam cada campo")]
    public void Fase_Invalida_AcumulaCitandoValorEBanca()
    {
        IdentificacaoECronogramaLidos lidos = Ler(Documento(FaseCom(DaFase(0, 0m, "SORTEIO"))));

        lidos.Cronograma.CronogramaFases.Single().BancasRequeridas.Should().BeEmpty();
        PartesRecusadas(lidos).Should().Equal(
            ("/cronograma/fases/0/bancasRequeridas/0/limiteDeCadastrosPorAvaliador", BancaErrorCodes.LimiteDeCadastrosInvalido),
            ("/cronograma/fases/0/bancasRequeridas/0/formaDeAtribuicaoAosAvaliadores", BancaErrorCodes.FormaDeAtribuicaoInvalida));
        Mensagens(lidos).Should().Equal(
            $"O limite de cadastros \"0\" informado na banca \"{Banca1}\" não é aceito. Informe um número inteiro maior que zero.",
            $"A forma de atribuição \"SORTEIO\" informada na banca \"{Banca1}\" não é aceita. Use automática, manual ou escolha pelo avaliador.");
    }

    [Fact(DisplayName = "Na fase, a recusa de tipo e a da distribuição na mesma banca acumulam, e a banca seguinte do mesmo tipo é citada pela posição")]
    public void Fase_TipoInexistenteEDistribuicaoInvalida_AcumulamEPosicaoNoTipo()
    {
        BancaNoDocumento semTipo = Banca(0, "banca_a", "TIPO-DIGITADO", [], null) with { FormaDeAtribuicaoAosAvaliadores = "SORTEIO" };

        IdentificacaoECronogramaLidos lidos = Ler(Documento(FaseCom(semTipo, DaFase(1, 1.5m, null), DaFase(2, null, null))));

        PartesRecusadas(lidos).Select(static parte => parte.Codigo).Should().Equal(
            FaseCronogramaErrorCodes.TipoBancaNaoEncontrado, BancaErrorCodes.FormaDeAtribuicaoInvalida, BancaErrorCodes.LimiteDeCadastrosInvalido);
        Mensagens(lidos)[1].Should().Contain("posição 1");
        Mensagens(lidos)[2].Should().Contain("\"1,5\"").And.Contain($"\"{Banca1}\"");
    }

    [Fact(DisplayName = "Na etapa, limite e forma válidos entram com os dois valores")]
    public void Etapa_Valida_EntraComADistribuicao()
    {
        EtapasLidas lidas = Ler(Etapa(0, "etapa_a").ComBancas(DaEtapa(0, 2m, "MANUAL")));

        BancaDaEtapa banca = lidas.Etapas.Single().Bancas.Single();
        (banca.Distribuicao.LimiteDeCadastrosPorAvaliador, banca.Distribuicao.FormaDeAtribuicaoAosAvaliadores).Should().Be((2, FormaDeAtribuicaoAosAvaliadores.Manual));
    }

    [Fact(DisplayName = "Na etapa, a banca sem a distribuição entra sem ela")]
    public void Etapa_Ausente_EntraSemDistribuicao()
    {
        EtapasLidas lidas = Ler(Etapa(0, "etapa_a").ComBancas(DaEtapa(0, null, null)));

        BancaDaEtapa banca = lidas.Etapas.Single().Bancas.Single();
        (banca.Distribuicao.LimiteDeCadastrosPorAvaliador, banca.Distribuicao.FormaDeAtribuicaoAosAvaliadores).Should().Be((null, null));
    }

    [Fact(DisplayName = "Na etapa, limite e forma inválidos acumulam com a consequência inválida da mesma banca, na ordem da leitura")]
    public void Etapa_Invalida_AcumulaComOutraRecusaIndependente()
    {
        BancaNoDocumento banca = DaEtapa(0, -3m, "SORTEIO") with { ConsequenciaDaAusencia = "CONSEQUENCIA-DIGITADA" };

        EtapasLidas lidas = Ler(Etapa(0, "etapa_a").ComBancas(banca));

        lidas.Etapas.Single().Bancas.Should().BeEmpty();
        PartesRecusadas(lidas).Should().Equal(
            ("/etapas/0/bancas/0/consequenciaDaAusencia", BancaErrorCodes.ConsequenciaDaAusenciaInvalida),
            ("/etapas/0/bancas/0/limiteDeCadastrosPorAvaliador", BancaErrorCodes.LimiteDeCadastrosInvalido),
            ("/etapas/0/bancas/0/formaDeAtribuicaoAosAvaliadores", BancaErrorCodes.FormaDeAtribuicaoInvalida));
        Mensagens(lidas)[1].Should().Be($"O limite de cadastros \"-3\" informado na banca \"{Banca1}\" não é aceito. Informe um número inteiro maior que zero.");
    }

    [Fact(DisplayName = "Na etapa, a segunda banca do mesmo tipo é citada como a segunda")]
    public void Etapa_SegundaBancaDoMesmoTipo_CitaAPosicaoNoTipo()
    {
        EtapasLidas lidas = Ler(Etapa(0, "etapa_a").ComBancas(DaEtapa(0, null, null), DaEtapa(1, null, "SORTEIO")));

        Mensagens(lidas).Should().ContainSingle().Which.Should().Contain($"\"{Banca2}\"");
    }
}
