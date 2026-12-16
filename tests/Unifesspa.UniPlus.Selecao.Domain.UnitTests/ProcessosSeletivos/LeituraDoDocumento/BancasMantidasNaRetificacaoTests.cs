namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

public sealed class BancasMantidasNaRetificacaoTests
{
    [Fact]
    public void Ler_RegrasAlteradasNasFasesEEtapas_LeAsBancasMantidasUmaVez()
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        AlteracoesDoDocumento alteracoes = new([Mudanca(false, "inscricao", "primeira"), Mudanca(false, "inscricao", "primeira", "suplentes"), Mudanca(true, "prova_objetiva", "etapa")]);
        BancasMantidasLidas lidas = BancasMantidasNaRetificacao.Ler(original, configuracao, alteracoes);
        lidas.DasFases["inscricao"].Should().ContainSingle().Which.Regra!.Suplentes.Should().Be(1);
        lidas.DasEtapas["prova_objetiva"].Should().ContainSingle().Which.Banca.Valor.Should().Be("etapa");
        lidas.Origem.PartesRecusadas.Should().BeEmpty();
    }

    [Fact]
    public void Ler_RegraInvalidaNaFase_AcumulaCausasEContinuaNasOutrasBancas()
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        BancaNoDocumento invalida = original.Fases[0].Bancas[0] with { PosicaoNoDocumento = 2, RegraDeDeliberacao = Votacao() with { Integrantes = 0, Suplentes = -1 } };
        DeclaracoesDoDocumento enviado = original with { Fases = [original.Fases[0] with { PosicaoNoDocumento = 4, Bancas = [invalida, original.Fases[0].Bancas[1]] }] };
        BancasMantidasLidas lidas = BancasMantidasNaRetificacao.Ler(enviado, configuracao, new([Mudanca(false, "inscricao", "primeira"), Mudanca(false, "inscricao", "segunda")]));
        lidas.DasFases["inscricao"].Should().ContainSingle().Which.Banca.Valor.Should().Be("segunda");
        lidas.Origem.PartesRecusadas.Select(p => p.Causa.Field).Should().Contain("/cronograma/fases/4/bancasRequeridas/2/regraDeDeliberacao/integrantes")
            .And.Contain("/cronograma/fases/4/bancasRequeridas/2/regraDeDeliberacao/suplentes");
    }

    [Fact]
    public void Ler_RegraInvalidaNaEtapa_PreservaPonteiroDoDocumento()
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        BancaNoDocumento banca = original.Etapas[0].Bancas[0] with { PosicaoNoDocumento = 2, RegraDeDeliberacao = Votacao() with { Suplentes = -1 } };
        DeclaracoesDoDocumento enviado = original with { Etapas = [original.Etapas[0] with { PosicaoNoDocumento = 3, Bancas = [banca] }] };
        BancasMantidasLidas lidas = BancasMantidasNaRetificacao.Ler(enviado, configuracao, new([Mudanca(true, "prova_objetiva", "etapa")]));
        lidas.Origem.PartesRecusadas.Should().ContainSingle().Which.Causa.Field.Should().Be("/etapas/3/bancas/2/regraDeDeliberacao/suplentes");
    }

    [Fact]
    public void Ler_RegraRemovida_RetornaNuloSemRecusa()
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        BancaNoDocumento banca = original.Fases[0].Bancas[0] with { RegraDeDeliberacao = null };
        DeclaracoesDoDocumento enviado = original with { Fases = [original.Fases[0] with { Bancas = [banca] }] };
        BancasMantidasLidas lidas = BancasMantidasNaRetificacao.Ler(enviado, configuracao, new([Mudanca(false, "inscricao", "primeira")]));
        lidas.DasFases["inscricao"].Should().ContainSingle().Which.Regra.Should().BeNull();
        lidas.Origem.PartesRecusadas.Should().BeEmpty();
    }

    [Fact]
    public void Ler_BancasIncluidasOuForaDaConfiguracao_IgnoraMesmoComDiferencas()
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        BancaNoDocumento nova = Banca(2, "nova", "ANALISE_RECURSOS", [], Votacao() with { Suplentes = -1 });
        DeclaracoesDoDocumento enviado = original with { Fases = [original.Fases[0] with { Bancas = [.. original.Fases[0].Bancas, nova] }, Fase(4, "nova_fase") with { Bancas = [nova] }] };
        AlteracoesDoDocumento alteracoes = new([Mudanca(false, "inscricao", "nova"), Mudanca(false, "nova_fase", "nova"), Mudanca(true, "inexistente", "nova")]);
        BancasMantidasLidas lidas = BancasMantidasNaRetificacao.Ler(enviado, configuracao, alteracoes);
        lidas.DasFases.Should().BeEmpty();
        lidas.DasEtapas.Should().BeEmpty();
        lidas.Origem.PartesRecusadas.Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ler_ItensAlteradosNaFaseOuEtapa_PreservaTextoEOrdem(bool naEtapa)
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        ItemDeConferenciaDeclarado[] itens = [new("segundo", "Texto alterado"), new("primeiro", "Outro texto")];
        DeclaracoesDoDocumento enviado = ComItens(original, naEtapa, itens);
        BancasMantidasLidas lidas = BancasMantidasNaRetificacao.Ler(enviado, configuracao, new([MudancaDeItens(naEtapa)]));
        lidas.Itens.Should().ContainSingle().Which.Itens.Select(i => (i.Chave.Valor, i.Texto, i.Posicao))
            .Should().Equal(("segundo", "Texto alterado", 1), ("primeiro", "Outro texto", 2));
        lidas.DasFases.Should().BeEmpty();
        lidas.DasEtapas.Should().BeEmpty();
        lidas.Origem.PartesRecusadas.Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ler_ListaDeItensAusente_RetornaListaVazia(bool naEtapa)
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        BancasMantidasLidas lidas = BancasMantidasNaRetificacao.Ler(ComItens(original, naEtapa, null), configuracao, new([MudancaDeItens(naEtapa)]));
        lidas.Itens.Should().ContainSingle().Which.Itens.Should().BeEmpty();
    }

    [Fact]
    public void Ler_ItensInvalidos_AcumulaPonteirosEContinuaNasRegrasEOutraBanca()
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        BancaNoDocumento primeira = original.Fases[0].Bancas[0] with { PosicaoNoDocumento = 2, ItensDeConferencia = [new("item", "Texto"), new("item", "")] };
        BancaNoDocumento segunda = original.Fases[0].Bancas[1] with { ItensDeConferencia = [new("outro", "Texto")] };
        DeclaracoesDoDocumento enviado = original with { Fases = [original.Fases[0] with { PosicaoNoDocumento = 4, Bancas = [primeira, segunda] }] };
        AlteracoesDoDocumento alteracoes = new([Mudanca(false, "inscricao", "primeira"), MudancaDeItens(false), MudancaDeItens(false, "segunda")]);
        BancasMantidasLidas lidas = BancasMantidasNaRetificacao.Ler(enviado, configuracao, alteracoes);
        lidas.DasFases["inscricao"].Should().ContainSingle().Which.Banca.Valor.Should().Be("primeira");
        lidas.Itens.Should().ContainSingle().Which.Banca.Valor.Should().Be("segunda");
        lidas.Origem.PartesRecusadas.Select(p => p.Causa.Field).Should().Equal(
            "/cronograma/fases/4/bancasRequeridas/2/itensDeConferencia/1/chave", "/cronograma/fases/4/bancasRequeridas/2/itensDeConferencia/1/texto");
    }

    [Fact]
    public void Ler_SomenteRegraAlterada_NaoLeItens()
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        BancasMantidasLidas lidas = BancasMantidasNaRetificacao.Ler(original, configuracao, new([Mudanca(false, "inscricao", "primeira")]));
        lidas.Itens.Should().BeEmpty();
        lidas.ComBancasNaFase("inscricao").Should().BeTrue();
        lidas.ComBancasNaEtapa("inscricao").Should().BeFalse();
    }

    [Fact]
    public void Ler_ItensDeBancasIncluidasOuForaDaConfiguracao_Ignora()
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        BancaNoDocumento nova = Banca(2, "nova", "ANALISE_RECURSOS", [], Votacao()) with { ItensDeConferencia = [new("item", "")] };
        DeclaracoesDoDocumento enviado = original with { Fases = [original.Fases[0] with { Bancas = [.. original.Fases[0].Bancas, nova] }, Fase(4, "nova_fase") with { Bancas = [nova] }] };
        AlteracoesDoDocumento alteracoes = new([MudancaDeItens(false, "nova"), new("/cronograma/fases", "nova_fase", "bancasRequeridas/nova/itensDeConferencia", "/exemplo", TipoDaAlteracao.CampoAlterado)]);
        BancasMantidasLidas lidas = BancasMantidasNaRetificacao.Ler(enviado, configuracao, alteracoes);
        lidas.Itens.Should().BeEmpty();
        lidas.Origem.PartesRecusadas.Should().BeEmpty();
    }

    [Fact]
    public void ConferenciasDasBancas_ItensAlterados_PreservaFiltroDeModalidades()
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        BancasMantidasLidas lidas = BancasMantidasNaRetificacao.Ler(ComItens(original, false, [new("item", "Texto")]), configuracao, new([MudancaDeItens(false)]));
        ChaveLocal chave = ChaveLocal.Criar("primeira").Value;
        IdentidadeDaBanca identidade = IdentidadeDaBanca.Criar(Guid.NewGuid(), chave, LugarDaBanca.Fase);
        identidade.ConciliarDeclaracao(new(chave, [], []));
        ConferenciaDaBancaDeclarada conferencia = lidas.ConferenciasDasBancas([identidade]).Buscar(chave)!;
        conferencia.Modalidades.Should().NotBeNull().And.BeEmpty();
        conferencia.Itens.Should().ContainSingle().Which.Texto.Should().Be("Texto");
        lidas.ComBancasNaFase("inscricao").Should().BeTrue();
        lidas.ComBancasNaEtapa("inscricao").Should().BeFalse();
    }

    [Fact]
    public void Ler_ListaDeItensEsvaziada_RetornaListaVazia()
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        BancasMantidasLidas lidas = BancasMantidasNaRetificacao.Ler(ComItens(original, false, []), configuracao, new([MudancaDeItens(false)]));
        lidas.Itens.Should().ContainSingle().Which.Itens.Should().BeEmpty();
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(false, false)]
    [InlineData(false, null)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(true, null)]
    public void Ler_ImpedimentoAlteradoNaFaseOuEtapa_LeValorSemOutrasDeclaracoes(bool naEtapa, bool? impedimento)
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        BancasMantidasLidas lidas = BancasMantidasNaRetificacao.Ler(ComImpedimento(original, naEtapa, impedimento), configuracao, new([MudancaDeImpedimento(naEtapa)]));
        ImpedimentoLidoDaBanca lido = lidas.Impedimentos.Should().ContainSingle().Subject;
        lido.Lugar.Should().Be(naEtapa ? LugarDaBanca.Etapa : LugarDaBanca.Fase);
        lido.ChaveDoLugar.Should().Be(naEtapa ? "prova_objetiva" : "inscricao");
        lido.Banca.Valor.Should().Be(naEtapa ? "etapa" : "primeira");
        lido.ImpedeQuemAvaliouDeJulgarORecurso.Should().Be(impedimento);
        lidas.DasFases.Should().BeEmpty();
        lidas.DasEtapas.Should().BeEmpty();
        lidas.Itens.Should().BeEmpty();
        lidas.Origem.PartesRecusadas.Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ler_SomenteRegraEItensAlterados_NaoLeImpedimento(bool naEtapa)
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        string lugar = naEtapa ? "prova_objetiva" : "inscricao";
        string banca = naEtapa ? "etapa" : "primeira";
        BancasMantidasLidas lidas = BancasMantidasNaRetificacao.Ler(ComImpedimento(original, naEtapa, true), configuracao,
            new([Mudanca(naEtapa, lugar, banca), MudancaDeItens(naEtapa)]));
        lidas.Impedimentos.Should().BeEmpty();
        lidas.Itens.Should().ContainSingle();
        (naEtapa ? lidas.DasEtapas : lidas.DasFases)[lugar].Should().ContainSingle();
        lidas.Origem.PartesRecusadas.Should().BeEmpty();
    }

    [Fact]
    public void Ler_ImpedimentoDeBancasIncluidasOuForaDaConfiguracao_Ignora()
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        BancaNoDocumento nova = Banca(2, "nova", "ANALISE_RECURSOS", [], Votacao()) with { ImpedeQuemAvaliouDeJulgarORecurso = true };
        DeclaracoesDoDocumento enviado = original with { Fases = [original.Fases[0] with { Bancas = [nova] }, Fase(4, "nova_fase") with { Bancas = [nova] }] };
        AlteracoesDoDocumento alteracoes = new([MudancaDeImpedimento(false, "inscricao", "nova"), MudancaDeImpedimento(false, "nova_fase", "nova"), MudancaDeImpedimento(true, "inexistente", "nova"), MudancaDeImpedimento(false)]);
        BancasMantidasLidas lidas = BancasMantidasNaRetificacao.Ler(enviado, configuracao, alteracoes);
        lidas.Impedimentos.Should().BeEmpty();
        lidas.Origem.PartesRecusadas.Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AcrescentarModalidades_ListaAlterada_LeBancaDaFaseOuEtapa(bool naEtapa)
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        DeclaracoesDoDocumento enviado = ComModalidades(original, naEtapa, ["AC"]);
        BancasMantidasLidas lidas = LerModalidades(enviado, configuracao, new([MudancaDeModalidades(naEtapa)]));
        ModalidadesLidasDaBanca banca = lidas.Modalidades.Should().ContainSingle().Subject;
        banca.Lugar.Should().Be(naEtapa ? LugarDaBanca.Etapa : LugarDaBanca.Fase);
        banca.ChaveDoLugar.Should().Be(naEtapa ? "prova_objetiva" : "inscricao");
        banca.Banca.Valor.Should().Be(naEtapa ? "etapa" : "primeira");
        banca.Modalidades!.Select(modalidade => modalidade.Codigo).Should().Equal("AC");
        lidas.Origem.PartesRecusadas.Should().BeEmpty();
    }

    [Fact]
    public void AcrescentarModalidades_ListaOmitida_RecusaDeclaracao()
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        BancasMantidasLidas lidas = LerModalidades(ComModalidades(original, false, null), configuracao, new([MudancaDeModalidades(false)]));
        lidas.Modalidades.Should().BeEmpty();
        lidas.Origem.PartesRecusadas.Should().ContainSingle().Which.Causa.Error.Code.Should().Be("Banca.ModalidadeDaConvocacaoObrigatoria");
    }

    [Fact]
    public void AcrescentarModalidades_BancaNaoAlterada_NaoLeNemRecusa()
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        BancasMantidasLidas lidas = LerModalidades(ComModalidades(original, false, ["DESCONHECIDA"]), configuracao, new([MudancaDeItens(false)]));
        lidas.Modalidades.Should().BeEmpty();
        lidas.Origem.PartesRecusadas.Should().BeEmpty();
    }

    [Fact]
    public void AcrescentarModalidades_CodigosDesconhecidoERepetido_RecusaBancaNoDocumento()
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        DeclaracoesDoDocumento enviado = ComModalidades(original, false, ["DESCONHECIDA", "AC", "AC"]);
        enviado = enviado with { Fases = [enviado.Fases[0] with { PosicaoNoDocumento = 4, Bancas = [enviado.Fases[0].Bancas[0] with { PosicaoNoDocumento = 2 }] }] };
        BancasMantidasLidas lidas = LerModalidades(enviado, configuracao, new([MudancaDeModalidades(false)]));
        lidas.Modalidades.Should().BeEmpty();
        lidas.Origem.PartesRecusadas.Select(parte => parte.Causa.Field).Should().Equal(
            "/cronograma/fases/4/bancasRequeridas/2/modalidadesDaConvocacao/0", "/cronograma/fases/4/bancasRequeridas/2/modalidadesDaConvocacao/2");
        lidas.Origem.PartesRecusadas.Should().OnlyContain(parte => parte.Causa.Error.Message.Contains("primeira"));
    }

    private static BancasMantidasLidas LerModalidades(DeclaracoesDoDocumento documento, ConfiguracaoDeclarada configuracao, AlteracoesDoDocumento alteracoes) =>
        BancasMantidasNaRetificacao.AcrescentarModalidades(BancasMantidasNaRetificacao.Ler(documento, configuracao, alteracoes), documento, configuracao, alteracoes, Cadastros("AC"));

    private static DeclaracoesDoDocumento ComModalidades(DeclaracoesDoDocumento documento, bool naEtapa, IReadOnlyList<string>? modalidades) =>
        naEtapa
            ? documento with { Etapas = [documento.Etapas[0] with { Bancas = [documento.Etapas[0].Bancas[0] with { ModalidadesDaConvocacao = modalidades }] }] }
            : documento with { Fases = [documento.Fases[0] with { Bancas = [documento.Fases[0].Bancas[0] with { ModalidadesDaConvocacao = modalidades }] }] };

    private static AlteracoesDoDocumento.Alteracao MudancaDeModalidades(bool naEtapa) =>
        new(naEtapa ? "/etapas" : "/cronograma/fases", naEtapa ? "prova_objetiva" : "inscricao",
            $"{(naEtapa ? "bancas/etapa" : "bancasRequeridas/primeira")}/modalidadesDaConvocacao", "/exemplo/modalidadesDaConvocacao", TipoDaAlteracao.CampoAlterado);

    private static DeclaracoesDoDocumento ComImpedimento(DeclaracoesDoDocumento documento, bool naEtapa, bool? impedimento) =>
        naEtapa
            ? documento with { Etapas = [documento.Etapas[0] with { Bancas = [documento.Etapas[0].Bancas[0] with { ImpedeQuemAvaliouDeJulgarORecurso = impedimento }] }] }
            : documento with { Fases = [documento.Fases[0] with { Bancas = [documento.Fases[0].Bancas[0] with { ImpedeQuemAvaliouDeJulgarORecurso = impedimento }] }] };

    private static AlteracoesDoDocumento.Alteracao MudancaDeImpedimento(bool naEtapa, string? lugar = null, string? banca = null) =>
        new(naEtapa ? "/etapas" : "/cronograma/fases", lugar ?? (naEtapa ? "prova_objetiva" : "inscricao"),
            $"{(naEtapa ? "bancas" : "bancasRequeridas")}/{banca ?? (naEtapa ? "etapa" : "primeira")}/impedeQuemAvaliouDeJulgarORecurso", "/exemplo", TipoDaAlteracao.CampoAlterado);

    private static DeclaracoesDoDocumento ComItens(DeclaracoesDoDocumento documento, bool naEtapa, IReadOnlyList<ItemDeConferenciaDeclarado>? itens) =>
        naEtapa
            ? documento with { Etapas = [documento.Etapas[0] with { Bancas = [documento.Etapas[0].Bancas[0] with { ItensDeConferencia = itens }] }] }
            : documento with { Fases = [documento.Fases[0] with { Bancas = [documento.Fases[0].Bancas[0] with { ItensDeConferencia = itens }] }] };

    private static AlteracoesDoDocumento.Alteracao MudancaDeItens(bool naEtapa, string? banca = null) =>
        new(naEtapa ? "/etapas" : "/cronograma/fases", naEtapa ? "prova_objetiva" : "inscricao",
            $"{(naEtapa ? "bancas" : "bancasRequeridas")}/{banca ?? (naEtapa ? "etapa" : "primeira")}/itensDeConferencia", "/exemplo", TipoDaAlteracao.CampoAlterado);

    private static DeclaracoesDoDocumento DocumentoComBancas()
    {
        DeclaracoesDoDocumento documento = ConfiguracaoLidaDeTeste.DocumentoComMotivos();
        BancaNoDocumento primeira = Banca(0, "primeira", "ANALISE_RECURSOS", [], Votacao());
        BancaNoDocumento segunda = Banca(1, "segunda", "ANALISE_RECURSOS", [], Votacao());
        BancaNoDocumento etapa = Banca(0, "etapa", "ANALISE_RECURSOS", [], Votacao());
        return documento with { Fases = [documento.Fases[0] with { Bancas = [primeira, segunda] }, documento.Fases[1]], Etapas = [documento.Etapas[0] with { Bancas = [etapa] }] };
    }

    private static AlteracoesDoDocumento.Alteracao Mudanca(bool naEtapa, string lugar, string banca, string? campo = null) =>
        new(naEtapa ? "/etapas" : "/cronograma/fases", lugar, $"{(naEtapa ? "bancas" : "bancasRequeridas")}/{banca}/regraDeDeliberacao{(campo is null ? "" : "/" + campo)}", "/exemplo", TipoDaAlteracao.CampoAlterado);

    private static DeclaracaoDaDeliberacao Votacao() => new("COLEGIADA_COM_VOTACAO", 3, 1,
        new(2, "MAIORIA_ABSOLUTA", "VOTO_DA_PRESIDENCIA", "PRESIDENCIA_NO_QUORUM", null));
}
