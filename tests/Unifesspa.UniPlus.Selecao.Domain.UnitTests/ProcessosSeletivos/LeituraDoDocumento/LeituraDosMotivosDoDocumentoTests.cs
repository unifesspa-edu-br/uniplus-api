namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ConfiguracaoLidaDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;

/// <summary>
/// Os motivos de decisão do documento viram a escolha do processo: a chave de fase ou de etapa que o documento não declara, o motivo
/// que o catálogo não conhece e a repetição são partes recusadas que apontam o item pela posição enviada, a que a leitura recusou
/// não ganha causa nova, e o motivo desativado no catálogo entra na escolha.
/// </summary>
public sealed class LeituraDosMotivosDoDocumentoTests
{
    private static MotivosLidos Lidos(params MotivoNoDocumento[] motivos) => Lidos(DocumentoComMotivos(motivos));

    private static MotivosLidos Lidos(DeclaracoesDoDocumento declaracoes)
    {
        CadastrosCitadosNoDocumento cadastros = CadastrosDaConfiguracaoLida();
        FasesLidas fases = LeituraDasFases.Ler(declaracoes.Fases, cadastros);

        return LeituraDosMotivosDoDocumento.Ler(declaracoes, cadastros, fases, LeituraDasEtapas.Ler(declaracoes.Etapas, fases, cadastros), NumeroDaVersao);
    }

    private static (string? Ponteiro, string Codigo)[] Recusas(MotivosLidos lidos) =>
        [.. lidos.Origem.PartesRecusadas.Select(static parte => (parte.Causa.Field, parte.Causa.Error.Code))];

    [Fact(DisplayName = "O motivo na fase e o motivo na etapa, com o catálogo conhecendo os dois, entram na escolha sem recusa")]
    public void MotivosConformes_EntramNaEscolha()
    {
        MotivosLidos lidos = Lidos(NaFase(0), NaEtapa(1));

        lidos.Escolhidos.Should().HaveCount(2);
        lidos.Escolhidos.Select(static motivo => motivo.Escolhido.Lugar.FaseCanonicaOrigemId.HasValue).Should().Equal(true, false);
        lidos.Escolhidos.Should().OnlyContain(static motivo => motivo.Escolhido.PendenteNa(NumeroDaVersao));
        Recusas(lidos).Should().BeEmpty();
    }

    [Fact(DisplayName = "A justificativa digitada e o motivo do catálogo vão para a escolha")]
    public void Escolha_CopiaOMotivoDoCatalogoEAJustificativa()
    {
        MotivosLidos lidos = Lidos(NaEtapa(0));

        lidos.Escolhidos[0].Escolhido.JustificativaDaInclusao.Should().Be("Justificativa digitada");
        lidos.Escolhidos[0].Escolhido.Descricao.Should().Be("Descrição de teste");
        lidos.Escolhidos[0].Origem!.Id.Should().Be(lidos.Escolhidos[0].Escolhido.MotivoDeDecisaoOrigemId);
    }

    [Fact(DisplayName = "O documento sem motivo não tem escolha nem recusa")]
    public void SemMotivos_NaoTemEscolha()
    {
        MotivosLidos lidos = Lidos();

        lidos.Escolhidos.Should().BeEmpty();
        Recusas(lidos).Should().BeEmpty();
    }

    [Fact(DisplayName = "A chave de fase que o documento não declara recusa a parte no campo da chave da fase")]
    public void ChaveDeFaseInexistente_RecusaNoCampoDaChave()
    {
        MotivosLidos lidos = Lidos(NaFase(0, "fase_inexistente"));

        Recusas(lidos).Should().Equal(("/motivosDeDecisao/0/faseChave", MotivoDeDecisaoErrorCodes.FaseOuEtapaNaoEncontrada));
        lidos.Escolhidos.Should().BeEmpty();
    }

    [Fact(DisplayName = "A chave de etapa que o documento não declara recusa a parte no campo da chave da etapa")]
    public void ChaveDeEtapaInexistente_RecusaNoCampoDaChave()
    {
        MotivosLidos lidos = Lidos(NaFase(0), NaEtapa(1, "etapa_inexistente"));

        Recusas(lidos).Should().Equal(("/motivosDeDecisao/1/etapaChave", MotivoDeDecisaoErrorCodes.FaseOuEtapaNaoEncontrada));
        lidos.Escolhidos.Should().HaveCount(1);
    }

    [Fact(DisplayName = "A chave de fase não vale como chave de etapa, e a de etapa não vale como de fase")]
    public void ChaveDeFaseNaoEChaveDeEtapa() =>
        Recusas(Lidos(NaFase(0, "prova_objetiva"), NaEtapa(1, "inscricao"))).Should().Equal(
            ("/motivosDeDecisao/0/faseChave", MotivoDeDecisaoErrorCodes.FaseOuEtapaNaoEncontrada),
            ("/motivosDeDecisao/1/etapaChave", MotivoDeDecisaoErrorCodes.FaseOuEtapaNaoEncontrada));

    [Fact(DisplayName = "O código que o catálogo não conhece, inclusive em outro tipo de decisão, recusa a parte no campo do código")]
    public void CodigoForaDoCatalogo_RecusaNoCampoDoCodigo() =>
        Recusas(Lidos(NaFase(0, codigo: "CODIGO_DESCONHECIDO"), NaFase(1, tipo: "ANALISE_DOCUMENTAL"))).Should().Equal(
            ("/motivosDeDecisao/0/codigo", MotivoDeDecisaoErrorCodes.NaoEncontrado),
            ("/motivosDeDecisao/1/codigo", MotivoDeDecisaoErrorCodes.NaoEncontrado));

    [Fact(DisplayName = "O motivo desativado no catálogo não é recusado na leitura: entra na escolha com a origem desativada")]
    public void MotivoDesativado_EntraNaEscolha()
    {
        MotivosLidos lidos = Lidos(NaFase(0, codigo: Desativado));

        Recusas(lidos).Should().BeEmpty();
        lidos.Escolhidos.Should().ContainSingle().Which.Origem!.Ativo.Should().BeFalse();
    }

    [Fact(DisplayName = "O motivo repetido no mesmo lugar e tipo é recusado na segunda ocorrência, e a primeira fica")]
    public void MotivoRepetido_RecusaASegundaOcorrencia()
    {
        MotivosLidos lidos = Lidos(NaFase(0), NaFase(1));

        Recusas(lidos).Should().Equal(("/motivosDeDecisao/1", MotivoDeDecisaoErrorCodes.JaEscolhido));
        lidos.Escolhidos.Should().HaveCount(1);
        lidos.Origem.PosicaoDeOrigem(LeituraDosMotivosDoDocumento.Lista, 0).Should().Be(0);
    }

    [Fact(DisplayName = "O mesmo motivo em outro lugar, ou outro motivo no mesmo lugar, não é repetição")]
    public void MesmoMotivoEmOutroLugar_NaoERepeticao()
    {
        MotivosLidos lidos = Lidos(NaFase(0), NaEtapa(1), NaFase(2, codigo: Desativado));

        lidos.Escolhidos.Should().HaveCount(3);
        Recusas(lidos).Should().BeEmpty();
    }

    [Fact(DisplayName = "A repetição de um motivo recusado não ganha causa de repetição: cada item tem só as causas dele")]
    public void RepeticaoDeMotivoRecusado_NaoGanhaCausaDeRepeticao() =>
        Recusas(Lidos(NaFase(0, codigo: "CODIGO_DESCONHECIDO"), NaFase(1, codigo: "CODIGO_DESCONHECIDO"))).Should().Equal(
            ("/motivosDeDecisao/0/codigo", MotivoDeDecisaoErrorCodes.NaoEncontrado),
            ("/motivosDeDecisao/1/codigo", MotivoDeDecisaoErrorCodes.NaoEncontrado));

    [Fact(DisplayName = "As causas independentes de um mesmo item voltam juntas, na posição enviada, mesmo com as declarações fora de ordem")]
    public void CausasDeUmItem_VoltamNaPosicaoEnviada() =>
        Recusas(Lidos(NaFase(1, "fase_inexistente", "CODIGO_DESCONHECIDO"), NaFase(0))).Should().Equal(
            ("/motivosDeDecisao/1/faseChave", MotivoDeDecisaoErrorCodes.FaseOuEtapaNaoEncontrada),
            ("/motivosDeDecisao/1/codigo", MotivoDeDecisaoErrorCodes.NaoEncontrado));

    [Fact(DisplayName = "O motivo sem tipo de decisão ou sem código não consulta o catálogo e fica fora sem causa de código nem de repetição")]
    public void MotivoSemTipoOuSemCodigo_FicaForaSemCausa()
    {
        MotivosLidos lidos = Lidos(NaFase(0, codigo: null), NaFase(1, codigo: null), NaFase(2, tipo: null));

        lidos.Escolhidos.Should().BeEmpty();
        Recusas(lidos).Should().BeEmpty();
    }

    [Fact(DisplayName = "O motivo na etapa que a leitura recusou fica fora sem causa nova, e o motivo da etapa conforme entra")]
    public void EtapaRecusada_NaoGanhaCausaNova()
    {
        DeclaracoesDoDocumento declaracoes = DocumentoComMotivos(NaEtapa(0, "etapa_recusada"), NaEtapa(1)) with
        {
            Etapas = [Etapa(0, "etapa_recusada", tipo: "TIPO_DIGITADO"), Etapa(1, "prova_objetiva")],
        };

        MotivosLidos lidos = Lidos(declaracoes);

        lidos.Escolhidos.Should().ContainSingle();
        Recusas(lidos).Should().BeEmpty();
    }

    [Fact(DisplayName = "A origem liga a posição da exportação à posição enviada, mesmo com os motivos fora da ordem canônica")]
    public void Origem_LigaAPosicaoDaExportacaoAEnviada()
    {
        MotivosLidos lidos = Lidos(NaFase(0, codigo: Desativado), NaFase(1, codigo: Ativo));

        lidos.Origem.PosicaoDeOrigem(LeituraDosMotivosDoDocumento.Lista, 0).Should().Be(1);
        lidos.Origem.PosicaoDeOrigem(LeituraDosMotivosDoDocumento.Lista, 1).Should().Be(0);
    }

    [Fact(DisplayName = "Nenhuma mensagem repete a chave, o código nem a justificativa digitados")]
    public void Mensagens_NaoRepetemTextoDigitado()
    {
        MotivoNoDocumento motivo = new(0, "chave_digitada", null, "TIPO_DIGITADO", "CODIGO_DIGITADO", "Justificativa digitada");

        string[] mensagens = [.. Lidos(motivo, motivo with { PosicaoNoDocumento = 1 }).Origem.PartesRecusadas.Select(static parte => parte.Causa.Error.Message)];

        mensagens.Should().HaveCount(4);
        mensagens.Should().AllSatisfy(static mensagem => mensagem.Should().NotContainAny("chave_digitada", "TIPO_DIGITADO", "CODIGO_DIGITADO", "Justificativa digitada"));
    }
}
