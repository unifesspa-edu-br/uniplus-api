namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Conferencias;

public sealed class RegraDoNomeAbreviadoNaVersaoPublicadaTests
{
    [Fact(DisplayName = "A versão que publica o nome abreviado devolve a regra de abreviação que gravou")]
    public void Ler_NomeAbreviado_DevolveARegraGravada()
    {
        SnapshotCanonico versao = Gravar(Entrada(ConfiguracaoDivulgacao.NomeAbreviado));

        Ler(versao).RegraDoNomeAbreviado.Should().Be("iniciais_mais_ultimo_sobrenome");
    }

    [Theory(DisplayName = "A versão que não publica o nome abreviado não devolve regra de abreviação")]
    [InlineData(ConfiguracaoDivulgacao.Nome)]
    [InlineData(null)]
    public void Ler_SemNomeAbreviado_RegraNula(string? campoDoNome) =>
        Ler(Gravar(Entrada(campoDoNome))).RegraDoNomeAbreviado.Should().BeNull();

    [Fact(DisplayName = "A retificação com a divulgação lida da versão grava o bloco da divulgação com os mesmos bytes")]
    public void Retificar_DivulgacaoLida_GravaOMesmoBloco()
    {
        EntradaCanonicalizacao entrada = Entrada(ConfiguracaoDivulgacao.NomeAbreviado);
        SnapshotCanonico abertura = Gravar(entrada);
        Declarar(entrada.Processo, Ler(abertura).DivulgacaoETaxa.ConfiguracaoDivulgacao);

        SnapshotCanonico retificada = Gravar(entrada with { Retificacao = new(Guid.CreateVersion7(), "Correção fictícia", []) });

        BlocoDaDivulgacao(retificada).Should().Equal(BlocoDaDivulgacao(abertura));
    }

    // Sem campo do nome, o processo fica sem divulgação declarada, e a versão grava só o número de inscrição.
    private static EntradaCanonicalizacao Entrada(string? campoDoNome)
    {
        EntradaCanonicalizacao entrada = ExemploDeConfiguracao.Entrada();
        entrada.Processo.DefinirTaxaInscricao(ConfiguracaoTaxaInscricao.Criar(false, null, null).Value!).IsSuccess.Should().BeTrue();
        if (campoDoNome is not null)
            Declarar(entrada.Processo, ConfiguracaoDivulgacao.Criar([ConfiguracaoDivulgacao.NumeroInscricao, campoDoNome], "Justificativa fictícia").Value!);
        TipoDeAtoCongelado ato = new("RESULTADO_CLASSIFICACAO", "Resultado da classificação", true, true, false);
        return entrada with { DadosDeCatalogo = new(TiposDeAtoCongelados: new Dictionary<string, TipoDeAtoCongelado> { [ato.Codigo] = ato }) };
    }

    private static void Declarar(ProcessoSeletivo processo, ConfiguracaoDivulgacao? divulgacao) =>
        processo.DefinirConfiguracaoDivulgacao(divulgacao).IsSuccess.Should().BeTrue();

    private static SnapshotCanonico Gravar(EntradaCanonicalizacao entrada) => new SnapshotPublicacaoCanonicalizer().Canonicalizar(entrada);

    private static ConfiguracaoPublicada Ler(SnapshotCanonico versao)
    {
        DocumentoCongelado documento = new(versao.Bytes, versao.SchemaVersion, PerfilCanonicoV1.Instancia.Algoritmo, new string('a', 64));
        Result<EnvelopeReidratado> lida = new EnvelopeCodec().Reidratar(
            VersaoConfiguracao.Abrir(Guid.CreateVersion7(), documento, Guid.CreateVersion7(), "usuario-ficticio", DateTimeOffset.UnixEpoch));
        lida.IsSuccess.Should().BeTrue(lida.Error?.Message);
        return lida.Value!.Configuracao;
    }

    private static byte[] BlocoDaDivulgacao(SnapshotCanonico versao) =>
        PerfilCanonicoV1.Instancia.Serializar(JsonNode.Parse(versao.Bytes)!["divulgacao"]!.DeepClone().AsObject());
}
