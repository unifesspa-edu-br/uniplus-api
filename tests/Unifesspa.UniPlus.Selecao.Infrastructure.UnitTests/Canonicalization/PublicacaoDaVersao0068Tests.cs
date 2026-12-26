namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Conferencias;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization.ApoioDasBancasCitadasNoEnvelope;

public sealed class PublicacaoDaVersao0068Tests
{
    [Fact]
    public void Publicar_LerExportarEImportar_ConservaDeclaracoes()
    {
        EntradaCanonicalizacao entrada = Entrada();
        SnapshotCanonico emitido = new SnapshotPublicacaoCanonicalizer().Canonicalizar(entrada);
        JsonObject payload = JsonNode.Parse(emitido.Bytes)!.AsObject();
        payload["tipoDeAtoDeReferenciaDaAnalise"]!.GetValue<string>().Should().Be("RESULTADO");
        DocumentoCongelado congelado = new(emitido.Bytes, emitido.SchemaVersion, emitido.AlgoritmoHash, entrada.HashDocumento);
        Result<EnvelopeReidratado> lido = new EnvelopeCodec().Reidratar(VersaoConfiguracao.Abrir(entrada.Processo.Id, congelado, Guid.NewGuid(), "usuario-ficticio", DateTimeOffset.UnixEpoch));
        lido.IsSuccess.Should().BeTrue(lido.Error?.Message);
        lido.Value!.Configuracao.TipoDeAtoDeReferenciaDaAnalise.Should().Be("RESULTADO");
        BancaDaEtapa banca = lido.Value.Configuracao.Avaliacao.Etapas.Single().Bancas.Single();
        banca.Distribuicao.CriterioDeAtribuicaoDoRecurso.Should().Be(CriterioDeAtribuicaoDoRecurso.QuemAvaliou);
        banca.PresidenciaPodeRedesignarAnalise.Should().BeFalse();
        banca.PresidenciaPodeRedesignarRecurso.Should().BeTrue();
        banca.BancaQueJulgaORecurso.Should().Be(BancaQueJulgaORecurso.PropriaBanca);
        ConferirExportacaoEImportacao(payload);
    }

    private static EntradaCanonicalizacao Entrada()
    {
        EntradaCanonicalizacao entrada = ExemploDeConfiguracao.Entrada();
        entrada = entrada with { Processo = ProcessoComTipoDeclarado(entrada.Processo) };
        entrada.Processo.DefinirTaxaInscricao(ConfiguracaoTaxaInscricao.Criar(false, null, null).Value!);
        BancaDaEtapa banca = BancaDaEtapa.Criar(Chave(), Tipo());
        banca.DeclararDistribuicaoDosCadastros(null, null, "banca", "QUEM_AVALIOU");
        banca.DeclararRedesignacao(false, true);
        banca.DeclararBancaQueJulgaORecurso(BancaQueJulgaORecurso.PropriaBanca);
        entrada.Processo.Etapas.Single().DefinirBancas([banca]);
        TipoDeAtoCongelado ato = new("RESULTADO_CLASSIFICACAO", "Resultado da classificação", true, true, false);
        return entrada with { DadosDeCatalogo = new(TiposDeAtoCongelados: new Dictionary<string, TipoDeAtoCongelado> { [ato.Codigo] = ato }) };
    }

    private static ProcessoSeletivo ProcessoComTipoDeclarado(ProcessoSeletivo original)
    {
        ConfiguracaoDeclarada declaracao = DeclaracaoComTipo(original)
            .ComPartesIncluidas([.. original.CronogramaFases], [.. original.Etapas]);
        ProcessoSeletivo processo = ProcessoSeletivo.NascerDoDocumentoDoRascunho(original.Id, original.UnidadeAdministradoraOrigemId, declaracao);
        processo.DefinirLocalidade(original.Localidade!).IsSuccess.Should().BeTrue();
        processo.DefinirAtendimentoEspecializado(original.AtendimentoEspecializado!).IsSuccess.Should().BeTrue();
        processo.DefinirDistribuicaoVagas([.. original.DistribuicaoVagas], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
        processo.DefinirClassificacao(original.Classificacao!).IsSuccess.Should().BeTrue();
        processo.DefinirOpcoesDeCurso(original.OpcoesDeCurso!).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static ConfiguracaoDeclarada DeclaracaoComTipo(ProcessoSeletivo original)
    {
        IdentidadeDoProcessoDeclarada identidade = original.Identidade;
        IdentificacaoNoDocumento identificacao = new(identidade.Nome, identidade.TipoProcesso!.Codigo, "CEPS", identidade.OrigemCandidatos, null, identidade.IdentificadorLegivel!.Value.Valor, null)
        { TipoDeAtoDeReferenciaDaAnalise = "RESULTADO" };
        CadastrosCitadosNoDocumento cadastros = new(DateTimeOffset.UnixEpoch)
        {
            TiposDeProcesso = new Dictionary<string, TipoProcessoSnapshot> { [identidade.TipoProcesso.Codigo] = identidade.TipoProcesso },
            Unidades = new Dictionary<string, UnidadeCitada> { ["CEPS"] = new(original.UnidadeAdministradoraOrigemId, identidade.UnidadeAdministradora!) },
        };
        return ConfiguracaoLida.Ler(new(identificacao, []), cadastros, 1, 100).Configuracao;
    }

    private static void ConferirExportacaoEImportacao(JsonObject payload)
    {
        JsonObject documento = ApoioDaProjecaoDaVersaoPublicada.CriarProjecao().Projetar(new(Guid.Empty, 1, DateTimeOffset.UnixEpoch, payload.ToJsonString())).Value!;
        JsonNode banca = documento["etapas"]![0]!["bancas"]![0]!;
        documento["identificacao"]!["tipoDeAtoDeReferenciaDaAnalise"]!.GetValue<string>().Should().Be("RESULTADO");
        banca["criterioDeAtribuicaoDoRecurso"]!.GetValue<string>().Should().Be("QUEM_AVALIOU");
        banca["presidenciaPodeRedesignarAnalise"]!.GetValue<bool>().Should().BeFalse();
        banca["presidenciaPodeRedesignarRecurso"]!.GetValue<bool>().Should().BeTrue();
        banca["bancaQueJulgaORecurso"]!.GetValue<string>().Should().Be("PROPRIA_BANCA");
        ConferirImportacao(documento, banca);
    }

    private static void ConferirImportacao(JsonObject documento, JsonNode banca)
    {
        PreparacaoDoDocumentoDoRascunho preparacao = new(new LeituraDoDocumentoDaConfiguracao(new EsquemaDoDocumentoDaConfiguracao()));
        Result<DocumentoPreparado> importado = preparacao.Preparar(documento.ToJsonString());
        importado.IsSuccess.Should().BeTrue(importado.Error?.Message);
        JsonObject guardado = JsonNode.Parse(importado.Value!.Documento.Conteudo)!.AsObject();
        JsonNode.DeepEquals(guardado["identificacao"]!["tipoDeAtoDeReferenciaDaAnalise"], documento["identificacao"]!["tipoDeAtoDeReferenciaDaAnalise"]).Should().BeTrue();
        JsonNode importada = guardado["etapas"]![0]!["bancas"]![0]!;
        foreach (string campo in new[] { "criterioDeAtribuicaoDoRecurso", "presidenciaPodeRedesignarAnalise", "presidenciaPodeRedesignarRecurso", "bancaQueJulgaORecurso" })
            JsonNode.DeepEquals(importada[campo], banca[campo]).Should().BeTrue(campo);
    }
}
