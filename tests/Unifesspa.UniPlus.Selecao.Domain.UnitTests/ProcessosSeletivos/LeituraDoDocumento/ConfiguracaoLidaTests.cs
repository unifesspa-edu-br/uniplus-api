namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ImportacaoDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ConfiguracaoLidaDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

/// <summary>
/// A configuração é montada do documento num ponto só: cada bloco entra pela leitura dele, o identificador em memória liga a chave
/// citada à parte adotada, a parte recusada suspende só o que depende dela, a chave que ninguém declara recusa a parte de quem a cita
/// e a origem final reúne os blocos na ordem da montagem.
/// </summary>
public sealed class ConfiguracaoLidaTests
{
    private static DeclaracoesDoDocumento Completo() => DocumentoComMotivos(NaFase(0), NaEtapa(1)) with
    {
        ProvaPresencial = new(true, [new("1504208", "PA")]),
        Importacao = new([new("INEP_RETORNO_ENEM", "v1")], "resultado"),
        CadastroDeReserva = [new(1, 3, "ASSUME_NA_MESMA_CHAMADA")],
        ManifestacaoDeInteresse = "UMA_VEZ",
    };

    [Fact(DisplayName = "A identificação, as fases e as etapas do documento entram na configuração, e um documento conforme não tem parte recusada")]
    public void Documento_Conforme_MontaIdentificacaoFasesEEtapas()
    {
        ConfiguracaoLida lida = LerConfiguracao(DocumentoComMotivos());

        lida.Configuracao.Identidade.Nome.Should().Be("Processo Seletivo de Exemplo 2027");
        lida.Configuracao.Cronograma.CronogramaFases.Select(static fase => fase.Chave.Valor).Should().Equal("inscricao", "resultado");
        lida.Configuracao.Avaliacao.Etapas.Select(static etapa => etapa.Chave.Valor).Should().Equal("prova_objetiva");
        PartesRecusadas(lida).Should().BeEmpty();
    }

    [Fact(DisplayName = "A prova presencial, a importação, o cadastro de reserva e a manifestação entram na configuração, e a importação liga a fase adotada")]
    public void Documento_Completo_MontaAsQuatroPropriedades()
    {
        ConfiguracaoLida lida = LerConfiguracao(Completo());
        ConfiguracaoDeclarada configuracao = lida.Configuracao;

        configuracao.ProvaPresencial!.Municipios.Should().ContainSingle();
        configuracao.ImportacaoDoResultado!.PrimeiraFaseDepoisDaImportacaoId.Should().Be(configuracao.Cronograma.CronogramaFases.Single(static fase => fase.Chave.Valor == "resultado").Id);
        configuracao.CadastroDeReserva.Chamadas.Should().ContainSingle();
        configuracao.ManifestacaoDeInteresse.Should().Be(ManifestacaoDeInteresse.UmaVez);
        PartesRecusadas(lida).Should().BeEmpty();
    }

    [Fact(DisplayName = "Os motivos do documento viram a escolha da versão que nasce e as declarações de motivo da configuração")]
    public void Motivos_ViramEscolhaEDeclaracoes()
    {
        ConfiguracaoLida lida = LerConfiguracao(Completo());

        lida.MotivosEscolhidos.Should().HaveCount(2);
        lida.Configuracao.MotivosDeDecisao.Should().HaveCount(2);
        lida.Configuracao.MotivosDeDecisao.Should().OnlyContain(static motivo => motivo.VersaoDeEntrada == NumeroDaVersao);
    }

    [Fact(DisplayName = "A fase que a leitura recusou suspende só a importação e o motivo que a citam, sem causa nova")]
    public void FaseRecusada_SuspendeSoOQueDependeDela()
    {
        DeclaracoesDoDocumento declaracoes = Completo() with
        {
            Fases = [Fase(0, "inscricao", "INSCRICAO"), Fase(1, "resultado", "FASE_INEXISTENTE")],
            MotivosDeDecisao = [NaFase(0, "resultado"), NaEtapa(1)],
        };

        ConfiguracaoLida lida = LerConfiguracao(declaracoes);

        PartesRecusadas(lida).Should().Equal(("/cronograma/fases/1/tipoFaseCodigo", FaseCronogramaErrorCodes.TipoFaseNaoEncontrado));
        lida.Configuracao.ImportacaoDoResultado!.PrimeiraFaseDepoisDaImportacaoId.Should().BeNull();
        lida.MotivosEscolhidos.Should().ContainSingle();
    }

    [Fact(DisplayName = "A importação que cita a primeira fase recusada fica só com a causa da fase: a conferência não diz que a primeira fase falta nem que está fora do cronograma")]
    public void PrimeiraFaseRecusada_SoTemACausaDaFase()
    {
        DeclaracoesDoDocumento declaracoes = Completo() with { Fases = [Fase(0, "inscricao", "INSCRICAO"), Fase(1, "resultado", "FASE_INEXISTENTE")] };

        ConfiguracaoLida lida = LerConfiguracao(declaracoes);

        PartesRecusadas(lida).Should().Equal(("/cronograma/fases/1/tipoFaseCodigo", FaseCronogramaErrorCodes.TipoFaseNaoEncontrado));
        ConferenciaDaImportacaoDoResultado.Julgar(lida.Configuracao).Causas.Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem fase recusada, a importação sem primeira fase continua recusada na conferência")]
    public void PrimeiraFaseNaoDeclarada_SemFaseRecusada_ContinuaRecusada()
    {
        DeclaracoesDoDocumento declaracoes = Completo() with { Importacao = new([new("INEP_RETORNO_ENEM", "v1")], null) };

        ConfiguracaoLida lida = LerConfiguracao(declaracoes);

        ConferenciaDaImportacaoDoResultado.Julgar(lida.Configuracao).Causas.Should().ContainSingle()
            .Which.Error.Code.Should().Be(ImportacaoDoResultadoErrorCodes.PrimeiraFasePorDeclarar);
    }

    [Fact(DisplayName = "A chave que nenhuma parte do documento declara recusa a parte de quem a cita, no campo da chave")]
    public void ChaveInexistente_RecusaAParteDeQuemCita()
    {
        DeclaracoesDoDocumento declaracoes = Completo() with
        {
            Importacao = new([new("INEP_RETORNO_ENEM", "v1")], "fase_inexistente"),
            MotivosDeDecisao = [NaFase(0, "fase_inexistente"), NaEtapa(1, "etapa_inexistente")],
        };

        ConfiguracaoLida lida = LerConfiguracao(declaracoes);

        PartesRecusadas(lida).Select(static parte => parte.Codigo).Should().Equal(
            DocumentoDaConfiguracaoErrorCodes.ChaveInexistente,
            MotivoDeDecisaoErrorCodes.FaseOuEtapaNaoEncontrada,
            MotivoDeDecisaoErrorCodes.FaseOuEtapaNaoEncontrada);
        PartesRecusadas(lida).Select(static parte => parte.Ponteiro).Skip(1).Should().Equal("/motivosDeDecisao/0/faseChave", "/motivosDeDecisao/1/etapaChave");
        lida.MotivosEscolhidos.Should().BeEmpty();
    }

    [Fact(DisplayName = "As partes recusadas vêm na ordem dos blocos da montagem: fases, prova presencial e motivos")]
    public void PartesRecusadas_VemNaOrdemDosBlocos()
    {
        DeclaracoesDoDocumento declaracoes = Completo() with
        {
            Fases = [Fase(0, "inscricao", "INSCRICAO"), Fase(1, "resultado", "FASE_INEXISTENTE")],
            ProvaPresencial = new(true, [new("999", "PA")]),
            MotivosDeDecisao = [NaFase(0, codigo: "CODIGO_DESCONHECIDO")],
        };

        ConfiguracaoLida lida = LerConfiguracao(declaracoes);

        lida.Configuracao.Origem.PartesRecusadas.Select(static parte => parte.Caminho).Distinct().Should().Equal("fases", DeclaracaoDaProvaPresencial.Campo, "motivosDeDecisao");
    }

    [Fact(DisplayName = "A posição de origem dos motivos liga a posição da exportação à da lista enviada")]
    public void Origem_LigaOsMotivosAPosicaoEnviada()
    {
        ConfiguracaoLida lida = LerConfiguracao(DocumentoComMotivos(NaFase(0, codigo: Desativado), NaFase(1)));

        lida.Configuracao.Origem.PosicaoDeOrigem(LeituraDosMotivosDoDocumento.Lista, 0).Should().Be(1);
    }

    [Fact(DisplayName = "A leitura exige o documento e os cadastros")]
    public void Argumentos_Nulos_Recusados()
    {
        Action semDocumento = () => ConfiguracaoLida.Ler(null!, CadastrosDaConfiguracaoLida(), NumeroDaVersao, LimiteDeMunicipios);
        Action semCadastros = () => ConfiguracaoLida.Ler(DocumentoComMotivos(), null!, NumeroDaVersao, LimiteDeMunicipios);

        semDocumento.Should().Throw<ArgumentNullException>();
        semCadastros.Should().Throw<ArgumentNullException>();
    }
}
