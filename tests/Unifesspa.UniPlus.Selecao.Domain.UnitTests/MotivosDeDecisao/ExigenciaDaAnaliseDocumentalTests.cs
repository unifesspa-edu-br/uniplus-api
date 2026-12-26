namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.MotivosDeDecisao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.DeclaracoesAdotadasDeTeste;

public sealed class ExigenciaDaAnaliseDocumentalTests
{
    private static ModeloDeFase Fase() => new("HABILITACAO", 1)
    {
        Nome = "Habilitação",
        UnidadeResponsavel = UnidadesDeTeste.Cga,
        Bancas = [BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental)],
        TiposDeDecisao = [TipoMotivoDeDecisao.AnaliseDocumental.Codigo()],
        OrganizadaEmChamadas = false,
    };

    private static MotivoDeDecisaoDoProcesso DeFaltaDeEnvio(LugarDaDecisao lugar) => MotivoDeDecisaoDoProcesso.Copiar(
        Guid.NewGuid(), lugar, ProcessoParaMotivos.Motivo(TipoMotivoDeDecisao.AnaliseDocumental, "SEM_DOCUMENTOS",
            SentidoDoMotivo.Desfavoravel, SubclassificacaoDaAnaliseDocumental.SemEnvio.Codigo()), 1, null);

    private static ConfiguracaoDeclarada EmChamadas() => Configuracao(Fase() with { OrganizadaEmChamadas = true });

    private static LugarDaDecisao DaPrimeiraFase(ConfiguracaoDeclarada configuracao) =>
        LugarDaDecisao.DaFase(configuracao.Cronograma.CronogramaFases[0].TipoFaseOrigemId);

    private static ConfiguracaoDeclarada Configuracao(ModeloDeFase fase, OrigemNoDocumento? origem = null) =>
        Lida([fase.Adotada()], [], origem ?? OrigemNoDocumento.Identidade);

    private static FieldError[] Faltas(ConfiguracaoDeclarada configuracao, params MotivoDeDecisaoDoProcesso[] escolhidos) =>
        [.. new ExigenciaDaAnaliseDocumental().FaltasDeCobertura(configuracao, LugaresDaDecisao.Da(configuracao), escolhidos)];

    private static MotivoDeDecisaoDoProcesso Escolha(ConfiguracaoDeclarada configuracao, TipoMotivoDeDecisao tipo, SentidoDoMotivo sentido, Guid? origemId = null)
    {
        MotivoDeDecisao motivo = ProcessoParaMotivos.Motivo(tipo, "DOCUMENTO_INSUFICIENTE", sentido);
        LugarDaDecisao lugar = LugarDaDecisao.DaFase(origemId ?? configuracao.Cronograma.CronogramaFases[0].TipoFaseOrigemId);
        return MotivoDeDecisaoDoProcesso.Copiar(Guid.NewGuid(), lugar, motivo, 1, null);
    }

    [Fact]
    public void Faltas_FaseDaCgaComBancaDeAnaliseDocumentalSemMotivo_RecusaOQueFalta()
    {
        FieldError falta = Faltas(Configuracao(Fase())).Should().ContainSingle().Which;
        falta.Field.Should().Be(MotivosEscolhidos.CampoDosMotivos);
        falta.Error.Code.Should().Be(MotivoDeDecisaoErrorCodes.CoberturaInsuficiente);
        falta.Error.Message.Should().Contain("Habilitação").And.Contain("desfavorável").And.Contain("Análise documental");
    }

    [Fact]
    public void Faltas_ApenasOMotivoDeFaltaDeEnvio_Recusa()
    {
        ConfiguracaoDeclarada configuracao = Configuracao(Fase());
        MotivoDeDecisao faltaDeEnvio = ProcessoParaMotivos.Motivo(TipoMotivoDeDecisao.AnaliseDocumental, "SEM_DOCUMENTOS",
            SentidoDoMotivo.Desfavoravel, SubclassificacaoDaAnaliseDocumental.SemEnvio.Codigo());
        LugarDaDecisao lugar = LugarDaDecisao.DaFase(configuracao.Cronograma.CronogramaFases[0].TipoFaseOrigemId);

        Faltas(configuracao, MotivoDeDecisaoDoProcesso.Copiar(Guid.NewGuid(), lugar, faltaDeEnvio, 1, null))
            .Should().ContainSingle().Which.Error.Code.Should().Be(MotivoDeDecisaoErrorCodes.CoberturaInsuficiente);
    }

    [Fact]
    public void Faltas_EmChamadasSemNenhumMotivo_RecusaOComumEDepoisODeFaltaDeEnvio()
    {
        FieldError[] faltas = Faltas(EmChamadas());

        faltas.Should().HaveCount(2).And.OnlyContain(f => f.Error.Code == MotivoDeDecisaoErrorCodes.CoberturaInsuficiente);
        faltas[0].Error.Message.Should().Contain("justificar o indeferimento");
        faltas[1].Error.Message.Should().Contain("Habilitação").And.Contain("não envia os documentos");
    }

    [Fact]
    public void Faltas_EmChamadasSemOMotivoDeFaltaDeEnvio_Recusa()
    {
        ConfiguracaoDeclarada configuracao = EmChamadas();

        Faltas(configuracao, Escolha(configuracao, TipoMotivoDeDecisao.AnaliseDocumental, SentidoDoMotivo.Desfavoravel))
            .Should().ContainSingle().Which.Error.Message.Should().Contain("não envia os documentos");
    }

    [Fact]
    public void Faltas_EmChamadasComApenasOMotivoDeFaltaDeEnvio_RecusaOComum()
    {
        ConfiguracaoDeclarada configuracao = EmChamadas();

        Faltas(configuracao, DeFaltaDeEnvio(DaPrimeiraFase(configuracao)))
            .Should().ContainSingle().Which.Error.Message.Should().Contain("justificar o indeferimento");
    }

    [Fact]
    public void Faltas_EmChamadasComOsDoisMotivos_Aceita()
    {
        ConfiguracaoDeclarada configuracao = EmChamadas();

        Faltas(configuracao, Escolha(configuracao, TipoMotivoDeDecisao.AnaliseDocumental, SentidoDoMotivo.Desfavoravel),
            DeFaltaDeEnvio(DaPrimeiraFase(configuracao))).Should().BeEmpty();
    }

    [Fact]
    public void Faltas_MotivoDeFaltaDeEnvioEscolhidoEmOutraFase_Recusa()
    {
        ConfiguracaoDeclarada configuracao = EmChamadas();

        Faltas(configuracao, Escolha(configuracao, TipoMotivoDeDecisao.AnaliseDocumental, SentidoDoMotivo.Desfavoravel),
            DeFaltaDeEnvio(LugarDaDecisao.DaFase(Guid.NewGuid()))).Should().ContainSingle();
    }

    [Fact]
    public void Faltas_EmChamadasComBancaQueNaoAvaliaAAnaliseDocumental_SemExigencia() =>
        Faltas(Configuracao(Fase() with { OrganizadaEmChamadas = true, Bancas = [BancasDeTeste.DaHomologacaoDasInscricoesDaFase()] }))
            .Should().BeEmpty();

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public void Faltas_EtapaDeFaseEmChamadasOuNao_CobraOMotivoDeFaltaDeEnvioSoNaPrimeira(bool emChamadas, int esperadas)
    {
        ModeloDeFase fase = Fase() with { OrganizadaEmChamadas = emChamadas, Bancas = [], AgrupaEtapas = true };
        ModeloDeEtapa etapa = new("Documentos")
        {
            FaseCodigo = fase.Codigo,
            Bancas = [BancasDeTeste.DaEtapa(TipoDeBanca.AnaliseDocumental)],
            TiposDeDecisao = [TipoMotivoDeDecisao.AnaliseDocumental.Codigo()],
        };

        Faltas(Lida([fase.Adotada()], [etapa.Adotada()], OrigemNoDocumento.Identidade)).Should().HaveCount(esperadas);
    }

    [Fact]
    public void Faltas_EtapaDeFaseEmChamadasComOsDoisMotivosNaEtapa_Aceita()
    {
        ModeloDeFase fase = Fase() with { OrganizadaEmChamadas = true, Bancas = [], AgrupaEtapas = true };
        ModeloDeEtapa etapa = new("Documentos")
        {
            FaseCodigo = fase.Codigo,
            Bancas = [BancasDeTeste.DaEtapa(TipoDeBanca.AnaliseDocumental)],
            TiposDeDecisao = [TipoMotivoDeDecisao.AnaliseDocumental.Codigo()],
        };
        ConfiguracaoDeclarada configuracao = Lida([fase.Adotada()], [etapa.Adotada()], OrigemNoDocumento.Identidade);
        LugarDaDecisao naEtapa = LugarDaDecisao.DaEtapa(configuracao.Avaliacao.Etapas[0].Id);
        MotivoDeDecisaoDoProcesso comum = MotivoDeDecisaoDoProcesso.Copiar(Guid.NewGuid(), naEtapa, ProcessoParaMotivos.Motivo(
            TipoMotivoDeDecisao.AnaliseDocumental, "DOCUMENTO_INSUFICIENTE", SentidoDoMotivo.Desfavoravel), 1, null);

        Faltas(configuracao, comum, DeFaltaDeEnvio(naEtapa)).Should().BeEmpty();
    }

    [Fact]
    public void Faltas_ApenasMotivoFavoravel_Recusa()
    {
        ConfiguracaoDeclarada configuracao = Configuracao(Fase());
        Faltas(configuracao, Escolha(configuracao, TipoMotivoDeDecisao.AnaliseDocumental, SentidoDoMotivo.Favoravel)).Should().ContainSingle();
    }

    [Fact]
    public void Faltas_MotivoDesfavoravelDeOutroTipo_Recusa()
    {
        ConfiguracaoDeclarada configuracao = Configuracao(Fase());
        Faltas(configuracao, Escolha(configuracao, TipoMotivoDeDecisao.HomologacaoDasInscricoes, SentidoDoMotivo.Desfavoravel)).Should().ContainSingle();
    }

    [Fact]
    public void Faltas_MotivoDesfavoravelEscolhidoEmOutraFase_Recusa()
    {
        ConfiguracaoDeclarada configuracao = Configuracao(Fase());
        Faltas(configuracao, Escolha(configuracao, TipoMotivoDeDecisao.AnaliseDocumental, SentidoDoMotivo.Desfavoravel, Guid.NewGuid())).Should().ContainSingle();
    }

    [Fact]
    public void Faltas_MotivoDesfavoravelDaAnaliseDocumentalEscolhido_Aceita()
    {
        ConfiguracaoDeclarada configuracao = Configuracao(Fase());
        Faltas(configuracao, Escolha(configuracao, TipoMotivoDeDecisao.AnaliseDocumental, SentidoDoMotivo.Desfavoravel)).Should().BeEmpty();
    }

    [Fact]
    public void Faltas_MotivoDesativadoNoCadastro_NaoContaParaACobertura()
    {
        ConfiguracaoDeclarada configuracao = Configuracao(Fase());
        MotivoDeDecisaoDoProcesso escolha = Escolha(configuracao, TipoMotivoDeDecisao.AnaliseDocumental, SentidoDoMotivo.Desfavoravel);
        MotivosEscolhidos motivos = new([new MotivoEscolhidoComOrigem(escolha, null)], 1);
        Faltas(configuracao, [.. motivos.QueCompoemAVersao(LugaresDaDecisao.Da(configuracao))]).Should().ContainSingle();
    }

    [Fact]
    public void Faltas_EtapaComBancaDeAnaliseDocumentalSemMotivo_RecusaNaEtapa()
    {
        ModeloDeEtapa etapa = new("Documentos") { Bancas = [BancasDeTeste.DaEtapa(TipoDeBanca.AnaliseDocumental)], TiposDeDecisao = [TipoMotivoDeDecisao.AnaliseDocumental.Codigo()] };
        ConfiguracaoDeclarada configuracao = Lida([], [etapa.Adotada()], OrigemNoDocumento.Identidade);
        Faltas(configuracao).Should().ContainSingle().Which.Error.Message.Should().Contain("etapa 'Documentos'");
    }

    [Fact]
    public void Faltas_BancaQueNaoAvaliaAAnaliseDocumental_SemExigencia() =>
        Faltas(Configuracao(Fase() with { Bancas = [BancasDeTeste.DaHomologacaoDasInscricoesDaFase()] })).Should().BeEmpty();

    [Fact]
    public void Faltas_FaseDeCodigoQualquerComBancaQueAvalia_ExigeOMotivo() =>
        Faltas(Configuracao(Fase() with { Codigo = "OUTRA_FASE" })).Should().ContainSingle();

    [Fact]
    public void Faltas_FaseDeAnaliseDocumentalSemBanca_SemExigencia() =>
        Faltas(Configuracao(Fase() with { Bancas = [] })).Should().BeEmpty();

    [Fact]
    public void TiposNaoDeclarados_BancaAvaliaEFaseNaoDeclaraOTipo_RecusaNoCampoDosTipos()
    {
        ConfiguracaoDeclarada configuracao = Configuracao(Fase() with { TiposDeDecisao = null });
        FieldError falta = new ExigenciaDaAnaliseDocumental().TiposNaoDeclarados(configuracao, LugaresDaDecisao.Da(configuracao)).Should().ContainSingle().Which;
        falta.Field.Should().Be("fases[0].tiposDeDecisao");
        falta.Error.Code.Should().Be(MotivoDeDecisaoErrorCodes.TipoDeDecisaoNaoDeclarado);
        Faltas(configuracao).Should().BeEmpty();
    }

    [Fact]
    public void TiposNaoDeclarados_ListaDeTiposRecusadaNaLeitura_SemJulgar()
    {
        ConfiguracaoDeclarada configuracao = Configuracao(Fase() with { TiposDeDecisao = null }, ComPartesRecusadas("fases[0].tiposDeDecisao"));
        new ExigenciaDaAnaliseDocumental().TiposNaoDeclarados(configuracao, LugaresDaDecisao.Da(configuracao)).Should().BeEmpty();
    }

    [Fact]
    public void Conferencia_LugaresSemAsLinhasDaConfiguracao_NaoJulgaOsLugaresAusentes()
    {
        ConfiguracaoDeclarada configuracao = Configuracao(Fase());
        LugaresDaDecisao lugares = LugaresDaDecisao.Das([], []);
        ExigenciaDaAnaliseDocumental exigencia = new();
        exigencia.TiposNaoDeclarados(configuracao, lugares).Should().BeEmpty();
        exigencia.FaltasDeCobertura(configuracao, lugares, []).Should().BeEmpty();
    }

    [Fact]
    public void Conferencia_EtapaComBancaAusenteDosLugares_NaoJulgaAEtapa()
    {
        ModeloDeEtapa etapa = new("Documentos") { Bancas = [BancasDeTeste.DaEtapa(TipoDeBanca.AnaliseDocumental)] };
        ConfiguracaoDeclarada configuracao = Lida([], [etapa.Adotada()], OrigemNoDocumento.Identidade);
        LugaresDaDecisao lugares = LugaresDaDecisao.Das([], []);
        ExigenciaDaAnaliseDocumental exigencia = new();
        exigencia.TiposNaoDeclarados(configuracao, lugares).Should().BeEmpty();
        exigencia.FaltasDeCobertura(configuracao, lugares, []).Should().BeEmpty();
    }

    [Fact]
    public void PartesRecusadasQueImpedemConhecer_ListaDeBancasDaFaseRecusada_CitaFase()
    {
        ConfiguracaoDeclarada configuracao = Configuracao(Fase(), ComPartesRecusadas($"fases[0].{FaseDeclarada.ListaDasBancasRequeridas}"));
        FaseOuEtapaCitada citada = new ExigenciaDaAnaliseDocumental().PartesRecusadasQueImpedemConhecer(configuracao).Should().ContainSingle().Which;
        citada.Tipo.Should().Be(TipoDaParteCitada.Fase);
        citada.Nome.Should().Be("Habilitação");
    }

    [Fact]
    public void PartesRecusadasQueImpedemConhecer_ListaDeBancasDaEtapaRecusada_CitaEtapa()
    {
        ModeloDeEtapa etapa = new("Documentos");
        ConfiguracaoDeclarada configuracao = Lida([], [etapa.Adotada()], ComPartesRecusadas($"etapas[0].{EtapaDeclarada.ListaDasBancas}"));
        FaseOuEtapaCitada citada = new ExigenciaDaAnaliseDocumental().PartesRecusadasQueImpedemConhecer(configuracao).Should().ContainSingle().Which;
        citada.Tipo.Should().Be(TipoDaParteCitada.Etapa);
        citada.Nome.Should().Be("Documentos");
    }

    [Fact]
    public void PartesRecusadasQueImpedemConhecer_SemParteRecusada_DevolveVazio() =>
        new ExigenciaDaAnaliseDocumental().PartesRecusadasQueImpedemConhecer(Configuracao(Fase())).Should().BeEmpty();

    [Fact]
    public void Painel_BancaDeAnaliseDocumentalSemMotivo_FicaPendente()
    {
        ConfiguracaoDeclarada configuracao = Configuracao(Fase());
        MotivoDeDecisao origem = ProcessoParaMotivos.Motivo(TipoMotivoDeDecisao.AnaliseDocumental, "DOCUMENTO_INSUFICIENTE", SentidoDoMotivo.Desfavoravel);
        MotivoDeDecisaoDoProcesso escolhido = MotivoDeDecisaoDoProcesso.Copiar(Guid.NewGuid(), LugarDaDecisao.DaFase(configuracao.Cronograma.CronogramaFases[0].TipoFaseOrigemId), origem, 1, null);
        ItensDosMotivosDeDecisao.Avaliar(configuracao, new MotivosEscolhidos([], 1))[2].Ok.Should().BeFalse();
        ItensDosMotivosDeDecisao.Avaliar(configuracao, new MotivosEscolhidos([new(escolhido, origem)], 1))[2].Ok.Should().BeTrue();
    }

    [Fact]
    public void Cobertura_FaseSemTipoEEtapaSemMotivo_AcumulaNaOrdemDasFasesDepoisDasEtapas()
    {
        ModeloDeEtapa etapa = new("Documentos") { Bancas = [BancasDeTeste.DaEtapa(TipoDeBanca.AnaliseDocumental)], TiposDeDecisao = [TipoMotivoDeDecisao.AnaliseDocumental.Codigo()] };
        ConfiguracaoDeclarada raiz = ProcessoParaMotivos.Rascunho("CADASTRO_UNICO").Declaracao();
        ModeloDeFase fase = Fase() with { TiposDeDecisao = [TipoMotivoDeDecisao.IsencaoDaTaxa.Codigo()] };
        ConfiguracaoDeclarada configuracao = Lida([fase.Adotada()], [etapa.Adotada()], OrigemNoDocumento.Identidade, raiz);
        FieldError[] faltas = [.. CoberturaDosMotivos.Faltas(configuracao, LugaresDaDecisao.Da(configuracao), [])];
        faltas.Select(static f => (f.Field, f.Error.Code)).Should().Equal(
            ("fases[0].tiposDeDecisao", MotivoDeDecisaoErrorCodes.TipoDeDecisaoNaoDeclarado),
            (MotivosEscolhidos.CampoDosMotivos, MotivoDeDecisaoErrorCodes.CoberturaInsuficiente),
            (MotivosEscolhidos.CampoDosMotivos, MotivoDeDecisaoErrorCodes.CoberturaInsuficiente),
            (MotivosEscolhidos.CampoDosMotivos, MotivoDeDecisaoErrorCodes.CoberturaInsuficiente));
        faltas[1].Error.Message.Should().Contain("isenção");
        faltas[2].Error.Message.Should().Contain("isenção");
        faltas[3].Error.Message.Should().Contain("etapa");
    }
}
