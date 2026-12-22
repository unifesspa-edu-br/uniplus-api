namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Conferencias;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization.ApoioDasBancasCitadasNoEnvelope;

public sealed class ConferenciasPublicadasNoEnvelopeTests
{
    [Theory]
    [InlineData("0.0.62")]
    [InlineData("0.0.63")]
    public void Reidratar_CondicaoDoPublicoEModalidades_PreservaDeclaracoes(string versao)
    {
        EntradaCanonicalizacao entrada = Entrada(true, false);
        entrada.Processo.Etapas.Single().DefinirCondicaoDoPublico(Predicado());
        SnapshotCanonico registro = new SnapshotPublicacaoCanonicalizer().Canonicalizar(entrada);

        ConfiguracaoPublicada publicada = Reidratar(entrada, ConverterParaVersaoAntiga(registro, versao));

        CondicaoDnf condicao = publicada.Avaliacao.Etapas.Single().CondicaoDoPublico!.Clausulas.Single().Condicoes.Single();
        condicao.Dado.Should().Be("DADO");
        condicao.Operador.Should().Be(Operador.AlgumDe);
        condicao.Valor.EnumerateArray().Select(static valor => valor.GetString()).Should().Equal("z", "a");
        Conferir(publicada.Cronograma.ConferenciasDasBancas.Buscar(Chave("banca_fase")), true, false);
        Conferir(publicada.Avaliacao.ConferenciasDasBancas.Buscar(Chave("banca_etapa")), true, false);
    }

    [Theory]
    [InlineData(Operador.Igual, "\"AC\"")]
    [InlineData(Operador.Diferente, "true")]
    [InlineData(Operador.Igual, "false")]
    [InlineData(Operador.MaiorIgual, "-9223372036854775808")]
    [InlineData(Operador.MenorIgual, "9223372036854775807")]
    [InlineData(Operador.AlgumDe, "[\"AC\",\"LB_PPI\"]")]
    [InlineData(Operador.NenhumDe, "[]")]
    [InlineData(Operador.NenhumDe, "[\"AC\"]")]
    [InlineData(Operador.AlgumDe, "[]")]
    [InlineData(Operador.Diferente, "\"AC\"")]
    [InlineData(Operador.Igual, "1")]
    [InlineData(Operador.Diferente, "1")]
    [InlineData(Operador.MaiorIgual, "1")]
    [InlineData(Operador.MenorIgual, "1")]
    public void Reidratar_CondicaoDoPublicoValida_PreservaValor(Operador operador, string valor)
    {
        EntradaCanonicalizacao entrada = Entrada(true, false);
        CondicaoDnf condicao = CondicaoDnf.Criar("DADO", operador, JsonDocument.Parse(valor).RootElement).Value!;
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, condicao)]).Value!;
        entrada.Processo.Etapas.Single().DefinirCondicaoDoPublico(predicado);

        ConfiguracaoPublicada publicada = Reidratar(entrada, new SnapshotPublicacaoCanonicalizer().Canonicalizar(entrada));

        publicada.Avaliacao.Etapas.Single().CondicaoDoPublico!.MesmoConteudo(predicado).Should().BeTrue();
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Reidratar_BancasDasFasesEEtapas_PreservaConferencias(bool filtro, bool temItens)
    {
        EntradaCanonicalizacao entrada = Entrada(filtro, temItens);
        SnapshotCanonico versaoPublicada = new SnapshotPublicacaoCanonicalizer().Canonicalizar(entrada);
        DocumentoCongelado documento = new(versaoPublicada.Bytes, versaoPublicada.SchemaVersion, versaoPublicada.AlgoritmoHash, entrada.HashDocumento);
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(entrada.Processo.Id, documento, Guid.NewGuid(), "usuario-ficticio", DateTimeOffset.UnixEpoch);
        Result<EnvelopeReidratado> lido = new EnvelopeCodec().Reidratar(versao);

        lido.IsSuccess.Should().BeTrue(lido.Error?.Message);
        Conferir(lido.Value!.Configuracao.Cronograma.ConferenciasDasBancas.Buscar(Chave("banca_fase")), filtro, temItens);
        Conferir(lido.Value.Configuracao.Avaliacao.ConferenciasDasBancas.Buscar(Chave("banca_etapa")), filtro, temItens);
    }

    [Theory]
    [InlineData(true, true, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    public void Canonicalizar_VersaoPublicadaAposMudancaDasIdentidades_PreservaBytesEHash(bool filtro, bool temItens, bool filtroVazio)
    {
        EntradaCanonicalizacao entrada = Entrada(filtro, temItens);
        if (filtroVazio)
            foreach (IdentidadeDaBanca identidade in entrada.Processo.IdentidadesDasBancas)
                identidade.ConciliarDeclaracao(new(identidade.Chave, [], Itens()));
        SnapshotPublicacaoCanonicalizer canonicalizador = new();
        SnapshotCanonico original = canonicalizador.Canonicalizar(entrada);
        ConfiguracaoPublicada publicada = Reidratar(entrada, original);
        foreach (IdentidadeDaBanca identidade in entrada.Processo.IdentidadesDasBancas)
            identidade.ConciliarDeclaracao(new(identidade.Chave, filtro ? null : Modalidades(), temItens ? [] : Itens()));
        SnapshotCanonico reescrito = canonicalizador.Canonicalizar(entrada with { ConfiguracaoPublicada = publicada });
        reescrito.Bytes.Should().Equal(original.Bytes);
        PerfilCanonicoV1.Instancia.HashHex(reescrito.Bytes).Should().Be(PerfilCanonicoV1.Instancia.HashHex(original.Bytes));
    }

    [Fact]
    public void Reidratar_FiltroDeclaradoEVazio_Recusa()
    {
        EntradaCanonicalizacao entrada = Entrada(true, false);
        foreach (IdentidadeDaBanca identidade in entrada.Processo.IdentidadesDasBancas)
            identidade.ConciliarDeclaracao(new(identidade.Chave, [], []));
        SnapshotCanonico versaoPublicada = new SnapshotPublicacaoCanonicalizer().Canonicalizar(entrada);
        DocumentoCongelado documento = new(versaoPublicada.Bytes, versaoPublicada.SchemaVersion, versaoPublicada.AlgoritmoHash, entrada.HashDocumento);
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(entrada.Processo.Id, documento, Guid.NewGuid(), "usuario-ficticio", DateTimeOffset.UnixEpoch);
        Result<EnvelopeReidratado> lido = new EnvelopeCodec().Reidratar(versao);
        lido.IsFailure.Should().BeTrue();
        lido.Error!.Message.Should().Contain("modalidadesDaConvocacao").And.Contain("vazia");
    }

    [Fact]
    public void Reidratar_FiltroVazioNaVersaoAntiga_PreservaDeclaracaoNasFasesEEtapas()
    {
        EntradaCanonicalizacao entrada = Entrada(true, false);
        foreach (IdentidadeDaBanca identidade in entrada.Processo.IdentidadesDasBancas)
            identidade.ConciliarDeclaracao(new(identidade.Chave, [], []));
        SnapshotCanonico versaoPublicada = new SnapshotPublicacaoCanonicalizer().Canonicalizar(entrada);
        DocumentoCongelado documento = DocumentoDaVersaoAntiga(versaoPublicada, entrada.HashDocumento);
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(entrada.Processo.Id, documento, Guid.NewGuid(), "usuario-ficticio", DateTimeOffset.UnixEpoch);

        Result<EnvelopeReidratado> lido = new EnvelopeCodec().Reidratar(versao);

        lido.IsSuccess.Should().BeTrue(lido.Error?.Message);
        lido.Value!.Configuracao.Cronograma.ConferenciasDasBancas.Buscar(Chave("banca_fase"))!.Modalidades.Should().NotBeNull().And.BeEmpty();
        lido.Value.Configuracao.Avaliacao.ConferenciasDasBancas.Buscar(Chave("banca_etapa"))!.Modalidades.Should().NotBeNull().And.BeEmpty();
    }

    private static DocumentoCongelado DocumentoDaVersaoAntiga(SnapshotCanonico versaoPublicada, string hashDocumento)
    {
        JsonObject documentoPublicado = JsonNode.Parse(versaoPublicada.Bytes)!.AsObject();
        CriterioDoRecursoNasBancasDoEnvelope.Retirar(documentoPublicado);
        documentoPublicado.Remove("preenchimentoDasVagas");
        documentoPublicado["ordemDeRemanejamento"] = new JsonObject { ["presente"] = false };
        documentoPublicado["etapas"]![0]!.AsObject().Remove("condicaoDoPublico");
        return new(PerfilCanonicoV1.Instancia.Serializar(documentoPublicado), "0.0.60", versaoPublicada.AlgoritmoHash, hashDocumento);
    }

    private static SnapshotCanonico ConverterParaVersaoAntiga(SnapshotCanonico versaoPublicada, string versao)
    {
        JsonObject documentoPublicado = JsonNode.Parse(versaoPublicada.Bytes)!.AsObject();
        CriterioDoRecursoNasBancasDoEnvelope.Retirar(documentoPublicado);
        documentoPublicado.Remove("preenchimentoDasVagas");
        documentoPublicado["ordemDeRemanejamento"] = new JsonObject { ["presente"] = false };
        return versaoPublicada with { Bytes = PerfilCanonicoV1.Instancia.Serializar(documentoPublicado), SchemaVersion = versao };
    }

    private static ConfiguracaoPublicada Reidratar(EntradaCanonicalizacao entrada, SnapshotCanonico versaoPublicada)
    {
        DocumentoCongelado documento = new(versaoPublicada.Bytes, versaoPublicada.SchemaVersion, versaoPublicada.AlgoritmoHash, entrada.HashDocumento);
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(entrada.Processo.Id, documento, Guid.NewGuid(), "usuario-ficticio", DateTimeOffset.UnixEpoch);
        Result<EnvelopeReidratado> lido = new EnvelopeCodec().Reidratar(versao);
        lido.IsSuccess.Should().BeTrue(lido.Error?.Message);
        return lido.Value!.Configuracao;
    }

    private static void Conferir(ConferenciaDaBancaDeclarada? conferencia, bool filtro, bool temItens)
    {
        conferencia.Should().NotBeNull();
        if (filtro)
            conferencia!.Modalidades!.Select(static modalidade => (modalidade.Codigo, modalidade.OrigemId)).Should().Equal(
                ("AC", Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa")), ("PPI", Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb")));
        else
            conferencia!.Modalidades.Should().BeNull();
        conferencia.Itens.Select(static item => (item.Chave.Valor, item.Texto, item.Posicao))
            .Should().Equal(temItens ? [("segundo", "Segundo item", 1), ("primeiro", "Primeiro item", 2), ("terceiro", "Terceiro item", 3)] : []);
        if (temItens) conferencia.Itens.Select(static item => item.CondicoesDeclaradas).Should().Equal(false, true, true);
    }

    private static EntradaCanonicalizacao Entrada(bool filtro, bool temItens)
    {
        EntradaCanonicalizacao entrada = ExemploDeConfiguracao.Entrada();
        entrada.Processo.Etapas.Single().DefinirBancas([BancaDaEtapa.Criar(Chave("banca_etapa"), Tipo())]);
        ProcessoSeletivo processo = ProcessoSeletivo.NascerDoDocumentoDoRascunho(entrada.Processo.Id,
            entrada.Processo.UnidadeAdministradoraOrigemId, entrada.Processo.Declaracao().ComPartesIncluidas([Fase()], []));
        foreach (IdentidadeDaBanca banca in processo.IdentidadesDasBancas)
            banca.ConciliarDeclaracao(new(banca.Chave, filtro ? Modalidades() : null, temItens ? Itens() : []));
        processo.DefinirTaxaInscricao(ConfiguracaoTaxaInscricao.Criar(false, null, null).Value!).IsSuccess.Should().BeTrue();
        TipoDeAtoCongelado ato = new("RESULTADO_CLASSIFICACAO", "Resultado da classificação", true, true, false);
        return entrada with { Processo = processo, DadosDeCatalogo = new(TiposDeAtoCongelados: new Dictionary<string, TipoDeAtoCongelado> { [ato.Codigo] = ato }) };
    }

    private static ModalidadeDaConvocacaoCopiada[] Modalidades() =>
    [
        ModalidadeDaConvocacaoCopiada.Criar("PPI", Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb")),
        ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa")),
    ];

    private static ItemDeConferencia[] Itens() =>
    [
        ItemDeConferencia.Criar(Chave("segundo"), "Segundo item", 1),
        ItemDeConferencia.Criar(Chave("primeiro"), "Primeiro item", 2, PredicadoDnf.SemClausula),
        ItemDeConferencia.Criar(Chave("terceiro"), "Terceiro item", 3, Predicado()),
    ];

    private static PredicadoDnf Predicado()
    {
        CondicaoDnf condicao = CondicaoDnf.Criar("DADO", Operador.AlgumDe, JsonSerializer.SerializeToElement(new[] { "z", "a" })).Value!;
        return PredicadoDnf.CriarDeCondicoesAgrupadas([(1, condicao)]).Value!;
    }

    private static FaseCronograma Fase() => FaseCronograma.Reidratar(Chave("fase_banca"), Guid.NewGuid(),
        OrigensDoTipoDeFaseDeTeste.Da(Guid.NewGuid(), "BANCA", OrigemDataFase.NoEdital, false, false, false, false),
        new DecisoesDeCronogramaDaFase(2, null, null, null), new PublicacoesDaFase([], null),
        [BancaRequerida.Criar(Chave("banca_fase"), Tipo(), [])]);
}
