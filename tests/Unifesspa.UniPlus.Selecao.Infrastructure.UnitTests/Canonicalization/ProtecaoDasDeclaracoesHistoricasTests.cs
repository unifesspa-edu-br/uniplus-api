namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

public sealed class ProtecaoDasDeclaracoesHistoricasTests
{
    [Theory]
    [InlineData("psr")]
    [InlineData("medicina")]
    public void DaVersao_EnvelopeHistorico_SoProtegeDeclaracoesDasFasesIniciadas(string processo)
    {
        ConfiguracaoPublicada configuracao = Ler(processo);
        FaseCronograma[] fases = [.. configuracao.Cronograma.CronogramaFases];
        DateTimeOffset instante = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        FasesIniciadas iniciadas = new(fases.Take(1).Select(static f => KeyValuePair.Create(f.TipoFaseOrigemId, f.UnidadeResponsavel?.OrigemId)));
        AndamentoDasFases andamento = new(fases, configuracao.Avaliacao.Etapas, new DadosDaExecucao { Instante = instante, FasesIniciadas = iniciadas, ItensPublicados = new HashSet<IdentidadeDoItemDoEdital>() });
        DeclaracoesAusentesEmFasesProtegidas ausencias = DeclaracoesAusentesEmFasesProtegidas.DaVersao(configuracao.Cronograma, configuracao.Avaliacao, andamento);

        ConferirFases(fases, iniciadas, ausencias);
        ConferirEtapas(configuracao, fases, iniciadas, ausencias);
    }

    private static void ConferirFases(FaseCronograma[] fases, FasesIniciadas iniciadas, DeclaracoesAusentesEmFasesProtegidas ausencias)
    {
        foreach (FaseCronograma fase in fases)
            foreach (BancaRequerida banca in fase.BancasRequeridas)
                ausencias.ModalidadesDaBancaDaFase(fase.Chave, banca.Chave).Should().Be(iniciadas.Contem(fase.TipoFaseOrigemId));
    }

    private static void ConferirEtapas(ConfiguracaoPublicada configuracao, FaseCronograma[] fases, FasesIniciadas iniciadas, DeclaracoesAusentesEmFasesProtegidas ausencias)
    {
        foreach (EtapaProcesso etapa in configuracao.Avaliacao.Etapas)
        {
            bool protegida = fases.Any(f => f.Codigo == etapa.FaseCodigo && iniciadas.Contem(f.TipoFaseOrigemId));
            ausencias.CondicaoDaEtapa(etapa.Chave).Should().Be(protegida);
            foreach (BancaDaEtapa banca in etapa.Bancas)
                ausencias.ModalidadesDaBancaDaEtapa(etapa.Chave, banca.Chave).Should().Be(protegida);
        }
    }

    private static ConfiguracaoPublicada Ler(string processo)
    {
        string caminho = Path.Combine(AppContext.BaseDirectory, "Canonicalization", "Fixtures", "historicos-prd", $"{processo}-publicado-em-producao.envelope.json");
        byte[] bytes = File.ReadAllBytes(caminho);
        string hash = JsonNode.Parse(bytes)!["hashesEdital"]!["hashSha256"]!.GetValue<string>();
        DocumentoCongelado documento = new(bytes, "0.0.59", PerfilCanonicoV1.Instancia.Algoritmo, hash);
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"), documento,
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"), "usuario-ficticio", DateTimeOffset.UnixEpoch);
        return new EnvelopeCodec().Reidratar(versao).Value!.Configuracao;
    }
}
