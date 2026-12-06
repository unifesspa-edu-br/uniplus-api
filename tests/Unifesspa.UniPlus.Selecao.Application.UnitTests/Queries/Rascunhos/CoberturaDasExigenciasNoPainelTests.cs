namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Rascunhos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Rascunhos.JulgamentoDoRascunhoDeTeste;

public sealed class CoberturaDasExigenciasNoPainelTests
{
    private const string Codigo = "exigencia_sem_regra_de_documento";
    private readonly JulgamentoDoRascunhoDeTeste _julgador = new();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DocumentoSemRegra_ImpedePublicacaoMesmoQuandoOpcional(bool obrigatorio)
    {
        ResultadoDoJulgamento julgamento = await JulgarAsync(obrigatorio, false);
        julgamento.Origem.PosicoesNoDocumento.PartesRecusadas.Should().BeEmpty();
        julgamento.ProcessoDoPainel.Declaracao().Exigencias.DocumentosExigidos.Should().ContainSingle();
        ItemConformidadeDto item = julgamento.Painel.Itens.Should().ContainSingle(i => i.Codigo == Codigo).Subject;
        item.Ok.Should().BeFalse();
        item.Dimensao.Should().Be(DimensaoConformidade.ExigenciasDocumentais);
        item.Mensagem.Should().Contain("COMPROVANTE — Comprovante fictício").And.NotContain("(comprovante)");
        julgamento.Conferencia.Errors.Should().ContainSingle(c => c.Error.Code == "ProcessoSeletivo.ConformidadeInsuficiente" && c.Origem == Codigo)
            .Which.Error.Message.Should().Contain("COMPROVANTE — Comprovante fictício");
    }

    [Fact]
    public async Task DocumentosSemRegra_TipoRepetidoIdentificaCadaChave()
    {
        ConfigurarTipo();
        string documentos = """{ "chave": "primeiro", "tipoDocumentoCodigo": "COMPROVANTE", "faseChave": "inscricao", "formularioCodigo": "INSCRICAO", "aplicabilidade": "GERAL", "formatosPermitidos": { "qualquer": true }, "obrigatorio": true }, { "chave": "segundo", "tipoDocumentoCodigo": "COMPROVANTE", "faseChave": "inscricao", "formularioCodigo": "INSCRICAO", "aplicabilidade": "GERAL", "formatosPermitidos": { "qualquer": true }, "obrigatorio": true }""";
        string original = """{ "chave": "comprovante", "tipoDocumentoCodigo": "COMPROVANTE", "faseChave": "inscricao", "formularioCodigo": "INSCRICAO", "aplicabilidade": "GERAL", "formatosPermitidos": { "qualquer": true }, "obrigatorio": true }""";
        string blocos = Blocos(true, string.Empty).Replace(original, documentos, StringComparison.Ordinal);
        ResultadoDoJulgamento julgamento = await _julgador.JulgarODocumentoAsync(DocumentoCom(Identificacao(), blocos));
        julgamento.Origem.PosicoesNoDocumento.PartesRecusadas.Should().BeEmpty();
        julgamento.ProcessoDoPainel.Declaracao().Exigencias.DocumentosExigidos.Should().HaveCount(2);
        julgamento.Conferencia.Errors.Should().ContainSingle(causa => causa.Origem == Codigo).Which.Error.Message
            .Should().Contain("COMPROVANTE — Comprovante fictício (primeiro); COMPROVANTE — Comprovante fictício (segundo)");
    }

    [Fact]
    public async Task DocumentoCitadoEmGrupo_PermiteConformidadeDocumental()
    {
        ResultadoDoJulgamento julgamento = await JulgarAsync(true, true);
        julgamento.Origem.PosicoesNoDocumento.PartesRecusadas.Should().BeEmpty();
        julgamento.ProcessoDoPainel.Declaracao().Exigencias.DocumentosExigidos.Should().ContainSingle();
        julgamento.ProcessoDoPainel.Declaracao().Exigencias.RegrasDeComprovacao.Should().Contain(r => r.Itens.Count == 1 && r.Itens[0].DocumentoExigidoId != null);
        julgamento.Painel.Itens.Should().ContainSingle(i => i.Codigo == Codigo && i.Ok && i.Dimensao == DimensaoConformidade.ExigenciasDocumentais);
        julgamento.Conferencia.Errors.Should().NotContain(c => c.Origem == Codigo);
    }

    [Fact]
    public async Task ListaDeRegrasRecusada_ItemConformeERecusaAparece()
    {
        ConfigurarTipo();
        ResultadoDoJulgamento julgamento = await _julgador.JulgarODocumentoAsync(DocumentoCom(Identificacao(), Blocos(true, """{ "forma": "DOCUMENTO", "exigenciaChave": "inexistente" }""")));
        julgamento.Origem.PosicoesNoDocumento.PartesRecusadas.Should().NotBeEmpty();
        julgamento.Painel.Itens.Should().ContainSingle(item => item.Codigo == Codigo && item.Ok);
        julgamento.Conferencia.Errors.Should().NotContain(causa => causa.Origem == Codigo);
        julgamento.Conferencia.Errors.Should().Contain(causa => causa.Field != null && causa.Field.Contains("regrasDeComprovacao", StringComparison.Ordinal));
    }

    [Fact]
    public async Task DocumentoSemRegraEOutraPendencia_ApresentaAmbasAsCausas()
    {
        ResultadoDoJulgamento julgamento = await JulgarAsync(true, false);
        julgamento.Conferencia.Errors.Where(causa => causa.Origem == Codigo || causa.Field == "/documentosExigidos/exigencias/0" && causa.Error.Code == ProcessoSeletivoErrorCodes.ConformidadeInsuficiente)
            .Select(causa => (causa.Field, causa.Origem)).Should().Equal(("/documentosExigidos", Codigo), ("/documentosExigidos/exigencias/0", null));
    }

    private void ConfigurarTipo()
    {
        TipoDocumentoView tipo = new(Guid.CreateVersion7(), "COMPROVANTE", "Comprovante fictício", "PESSOAL", ClassificacaoDeProtecao.Pessoal,
            "Comprovação documental", "CUMPRIMENTO_OBRIGACAO_LEGAL", true);
        _julgador.Cenario.TiposDeDocumento.ListarVivosPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns([tipo]);
    }

    private async Task<ResultadoDoJulgamento> JulgarAsync(bool obrigatorio, bool comRegra)
    {
        ConfigurarTipo();
        string regra = comRegra ? """{ "forma": "QUANTIDADE_MINIMA_DE_ITENS", "quantidadeMinima": 1, "itens": [{ "forma": "DOCUMENTO", "exigenciaChave": "comprovante" }] }""" : string.Empty;
        return await _julgador.JulgarODocumentoAsync(DocumentoCom(Identificacao(), Blocos(obrigatorio, regra)));
    }

    private static string Blocos(bool obrigatorio, string regra) => $$"""
        "cronograma": { "fases": [{ "chave": "inscricao", "tipoFaseCodigo": "INSCRICAO" }] },
        "formularios": [{ "codigo": "INSCRICAO", "obrigatorio": true, "faseChave": "inscricao", "titulo": "Inscrição", "inicioDoEnvio": "2027-03-01T00:00:00Z", "fimDoEnvio": "2027-03-10T00:00:00Z", "consequenciaDaFaltaDeEnvio": "ELIMINA_DO_PROCESSO", "paginas": [{ "codigo": "DADOS", "ordem": 0, "tipo": "SECAO", "titulo": "Dados" }, { "codigo": "REVISAO", "ordem": 1, "tipo": "BLOCO", "bloco": "REVISAO_E_ACEITE", "titulo": "Revisão" }], "itens": [] }],
        "documentosExigidos": { "exigencias": [{ "chave": "comprovante", "tipoDocumentoCodigo": "COMPROVANTE", "faseChave": "inscricao", "formularioCodigo": "INSCRICAO", "aplicabilidade": "GERAL", "formatosPermitidos": { "qualquer": true }, "obrigatorio": {{obrigatorio.ToString().ToLowerInvariant()}} }], "regrasDeComprovacao": [ {{regra}} ] },
        """;
}
