namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;

/// <summary>A forma da sessão e a liberação da declaração entram como declaradas; cada recusa cita valor e banca, acumula com as demais da banca e deixa a banca de fora.</summary>
public sealed class LeituraDaSessaoEDaLiberacaoDasBancasTests
{
    private static readonly string Banca1 = $"{TipoDeBanca.AnaliseDeRecursos.Rotulo()} 1";
    private static readonly DateTimeOffset Data = new(2027, 2, 1, 3, 0, 0, TimeSpan.Zero);

    private const string NaFase = "/cronograma/fases/0/bancasRequeridas/0/";
    private const string NaEtapa = "/etapas/0/bancas/0/";

    private static readonly (string?, string)[] SequenciaDaFase =
    [
        (NaFase + "tipoBancaCodigo", FaseCronogramaErrorCodes.TipoBancaNaoEncontrado),
        (NaFase + "categoriasDocumentoCodigos/0", FaseCronogramaErrorCodes.CategoriaDocumentoNaoEncontrada),
        (NaFase + "regraDeDeliberacao/integrantes", BancaErrorCodes.IntegrantesInvalidos),
        (NaFase + "consequenciaDaAusencia", BancaErrorCodes.ConsequenciaDaAusenciaInvalida),
        (NaFase + "limiteDeCadastrosPorAvaliador", BancaErrorCodes.LimiteDeCadastrosInvalido),
        (NaFase + "formaDeAtribuicaoAosAvaliadores", BancaErrorCodes.FormaDeAtribuicaoInvalida),
        (NaFase + "formaDaSessao", BancaErrorCodes.FormaDaSessaoIncoerente),
        (NaFase + "declaracaoDeParticipacao/liberacao", BancaErrorCodes.LiberacaoDaDeclaracaoIncoerente),
    ];

    private static readonly (string?, string)[] SequenciaDaEtapa =
    [
        (NaEtapa + "tipoBancaCodigo", EtapaProcessoErrorCodes.TipoBancaNaoEncontradoOuInativo),
        (NaEtapa + "regraDeDeliberacao/integrantes", BancaErrorCodes.IntegrantesInvalidos),
        (NaEtapa + "consequenciaDaAusencia", BancaErrorCodes.ConsequenciaDaAusenciaInvalida),
        (NaEtapa + "limiteDeCadastrosPorAvaliador", BancaErrorCodes.LimiteDeCadastrosInvalido),
        (NaEtapa + "formaDeAtribuicaoAosAvaliadores", BancaErrorCodes.FormaDeAtribuicaoInvalida),
        (NaEtapa + "formaDaSessao", BancaErrorCodes.FormaDaSessaoIncoerente),
        (NaEtapa + "declaracaoDeParticipacao/liberacao", BancaErrorCodes.LiberacaoDaDeclaracaoIncoerente),
    ];

    private static FaseNoDocumento FaseCom(params BancaNoDocumento[] bancas) => Fase(0, "recurso", "RECURSO") with { Bancas = bancas };

    private static BancaNoDocumento DaFase(SessaoDeclarada? sessao, LiberacaoDeclarada? liberacao) =>
        Banca(0, "banca_0", "ANALISE_RECURSOS", [], null) with { FormaDaSessao = sessao, LiberacaoDaDeclaracao = liberacao };

    private static BancaNoDocumento DaEtapa(SessaoDeclarada? sessao, LiberacaoDeclarada? liberacao) =>
        BancaDaEtapa(0, "banca_0") with { FormaDaSessao = sessao, LiberacaoDaDeclaracao = liberacao };

    [Fact(DisplayName = "A banca da fase com sessão presencial e liberação válidas entra com os dois blocos")]
    public void Fase_Valida_EntraComSessaoELiberacao()
    {
        IdentificacaoECronogramaLidos lidos = Ler(Documento(FaseCom(DaFase(new("PRESENCIAL", "Sala 3"), new(Data)))));

        BancaRequerida banca = lidos.Cronograma.CronogramaFases.Single().BancasRequeridas.Single();
        (banca.Sessao?.Forma, banca.Sessao?.Local, banca.Sessao?.EnderecoInstitucional, banca.Liberacao?.Data).Should().Be(("PRESENCIAL", "Sala 3", null, Data));
        lidos.Origem.PartesRecusadas.Should().BeEmpty();
    }

    [Fact(DisplayName = "A banca da fase sem os blocos entra sem sessão e sem liberação")]
    public void Fase_Ausente_EntraSemDeclaracoes()
    {
        IdentificacaoECronogramaLidos lidos = Ler(Documento(FaseCom(DaFase(null, null))));

        BancaRequerida banca = lidos.Cronograma.CronogramaFases.Single().BancasRequeridas.Single();
        (banca.Sessao?.Forma, banca.Sessao?.Local, banca.Sessao?.EnderecoInstitucional, banca.Liberacao?.Data).Should().Be((null, null, null, null));
    }

    [Fact(DisplayName = "Na fase, sessão e liberação inválidas acumulam com a consequência inválida, na ordem da leitura, e deixam a banca de fora")]
    public void Fase_Invalida_AcumulaComOutraRecusaIndependente()
    {
        BancaNoDocumento banca = DaFase(new("OUTRA"), new(null, "MARCO")) with { ConsequenciaDaAusencia = "CONSEQUENCIA-DIGITADA" };

        IdentificacaoECronogramaLidos lidos = Ler(Documento(FaseCom(banca)));

        lidos.Cronograma.CronogramaFases.Single().BancasRequeridas.Should().BeEmpty();
        PartesRecusadas(lidos).Should().Equal(
            ("/cronograma/fases/0/bancasRequeridas/0/consequenciaDaAusencia", BancaErrorCodes.ConsequenciaDaAusenciaInvalida),
            ("/cronograma/fases/0/bancasRequeridas/0/formaDaSessao", BancaErrorCodes.FormaDaSessaoIncoerente),
            ("/cronograma/fases/0/bancasRequeridas/0/declaracaoDeParticipacao/liberacao", BancaErrorCodes.LiberacaoDaDeclaracaoIncoerente));
        Mensagens(lidos)[1].Should().StartWith($"A forma da sessão \"OUTRA\" informada na banca \"{Banca1}\"");
        Mensagens(lidos)[2].Should().StartWith($"O marco de liberação \"MARCO\" informado na banca \"{Banca1}\" não é reconhecido.");
    }

    [Fact(DisplayName = "Na fase, o marco é recusado mesmo junto de uma data válida")]
    public void Fase_MarcoComData_Recusa()
    {
        IdentificacaoECronogramaLidos lidos = Ler(Documento(FaseCom(DaFase(null, new(Data, "RESULTADO_DEFINITIVO_PUBLICADO")))));

        PartesRecusadas(lidos).Should().Equal(("/cronograma/fases/0/bancasRequeridas/0/declaracaoDeParticipacao/liberacao", BancaErrorCodes.LiberacaoDaDeclaracaoIncoerente));
    }

    [Fact(DisplayName = "Na fase, a data com deslocamento diferente de UTC é recusada com a mensagem do domínio")]
    public void Fase_DataForaDoUtc_RecusaDizendoQueNaoEstaEmUtc()
    {
        DateTimeOffset local = new(2027, 2, 1, 0, 0, 0, TimeSpan.FromHours(-3));

        IdentificacaoECronogramaLidos lidos = Ler(Documento(FaseCom(DaFase(null, new(local)))));

        PartesRecusadas(lidos).Should().Equal(("/cronograma/fases/0/bancasRequeridas/0/declaracaoDeParticipacao/liberacao", BancaErrorCodes.LiberacaoDaDeclaracaoIncoerente));
        Mensagens(lidos).Single().Should().Contain("-03:00").And.Contain("não está em UTC");
    }

    [Fact(DisplayName = "Na fase, todas as recusas independentes da mesma banca vêm juntas, na ordem da leitura")]
    public void Fase_TodasAsRecusasIndependentes_ComparaASequenciaCompleta()
    {
        DeclaracaoDaDeliberacao regra = new(ModoDeDeliberacao.ColegiadaComVotacao.Codigo(), 0, 0, new(0, CriterioDeVotacao.MaioriaSimples.Codigo(), null, EncerramentoDaVotacao.PresidenciaNoQuorum.Codigo(), null));
        BancaNoDocumento banca = Banca(0, "banca_0", "TIPO-DIGITADO", ["CATEGORIA-DIGITADA"], regra) with
        {
            ConsequenciaDaAusencia = "CONSEQUENCIA-DIGITADA",
            LimiteDeCadastrosPorAvaliador = 0m,
            FormaDeAtribuicaoAosAvaliadores = "SORTEIO",
            FormaDaSessao = new("OUTRA"),
            LiberacaoDaDeclaracao = new(null, "MARCO"),
        };

        IdentificacaoECronogramaLidos lidos = Ler(Documento(FaseCom(banca)));

        PartesRecusadas(lidos).Select(static parte => (parte.Ponteiro, parte.Codigo)).Should().Equal(SequenciaDaFase);
    }

    [Fact(DisplayName = "Na etapa, todas as recusas independentes da mesma banca vêm juntas, na ordem da leitura")]
    public void Etapa_TodasAsRecusasIndependentes_ComparaASequenciaCompleta()
    {
        DeclaracaoDaDeliberacao regra = new(ModoDeDeliberacao.ColegiadaComVotacao.Codigo(), 0, 0, new(0, CriterioDeVotacao.MaioriaSimples.Codigo(), null, EncerramentoDaVotacao.PresidenciaNoQuorum.Codigo(), null));
        BancaNoDocumento banca = BancaDaEtapa(0, "banca_0") with
        {
            TipoBancaCodigo = "TIPO-DIGITADO",
            RegraDeDeliberacao = regra,
            ConsequenciaDaAusencia = "CONSEQUENCIA-DIGITADA",
            LimiteDeCadastrosPorAvaliador = 0m,
            FormaDeAtribuicaoAosAvaliadores = "SORTEIO",
            FormaDaSessao = new("OUTRA"),
            LiberacaoDaDeclaracao = new(null, "MARCO"),
        };

        EtapasLidas lidas = Ler(Etapa(0, "etapa_a").ComBancas(banca));

        PartesRecusadas(lidas).Select(static parte => (parte.Ponteiro, parte.Codigo)).Should().Equal(SequenciaDaEtapa);
    }

    [Fact(DisplayName = "Na etapa, a videoconferência com liberação válidas entra com os dois blocos")]
    public void Etapa_Valida_EntraComSessaoELiberacao()
    {
        EtapasLidas lidas = Ler(Etapa(0, "etapa_a").ComBancas(DaEtapa(new("VIDEOCONFERENCIA", EnderecoInstitucional: "https://sala.exemplo.test/a"), new(Data))));

        BancaDaEtapa banca = lidas.Etapas.Single().Bancas.Single();
        (banca.Sessao?.Forma, banca.Sessao?.Local, banca.Sessao?.EnderecoInstitucional, banca.Liberacao?.Data).Should().Be(("VIDEOCONFERENCIA", null, "https://sala.exemplo.test/a", Data));
    }

    [Fact(DisplayName = "Na etapa, a banca sem os blocos entra sem sessão e sem liberação")]
    public void Etapa_Ausente_EntraSemDeclaracoes()
    {
        EtapasLidas lidas = Ler(Etapa(0, "etapa_a").ComBancas(DaEtapa(null, null)));

        BancaDaEtapa banca = lidas.Etapas.Single().Bancas.Single();
        (banca.Sessao?.Forma, banca.Liberacao?.Data).Should().Be((null, null));
    }

    [Fact(DisplayName = "Na etapa, sessão e liberação inválidas acumulam com a distribuição inválida da mesma banca, na ordem da leitura")]
    public void Etapa_Invalida_AcumulaComOutraRecusaIndependente()
    {
        BancaNoDocumento banca = DaEtapa(new("PRESENCIAL", EnderecoInstitucional: "https://sala.exemplo.test"), new(null)) with { LimiteDeCadastrosPorAvaliador = 0m };

        EtapasLidas lidas = Ler(Etapa(0, "etapa_a").ComBancas(banca));

        lidas.Etapas.Single().Bancas.Should().BeEmpty();
        PartesRecusadas(lidas).Should().Equal(
            ("/etapas/0/bancas/0/limiteDeCadastrosPorAvaliador", BancaErrorCodes.LimiteDeCadastrosInvalido),
            ("/etapas/0/bancas/0/formaDaSessao", BancaErrorCodes.FormaDaSessaoIncoerente),
            ("/etapas/0/bancas/0/declaracaoDeParticipacao/liberacao", BancaErrorCodes.LiberacaoDaDeclaracaoIncoerente));
        Mensagens(lidas)[2].Should().StartWith($"A data de liberação da declaração não foi informada na banca \"{Banca1}\"");
    }
}
