namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

public sealed class RemanejamentoPublicadoNosProcessosEmProducaoTests
{
    [Theory]
    [InlineData("psr")]
    [InlineData("medicina")]
    public void Conferir_QuadroDaExportacao_NaoRecusa(string processo)
    {
        List<LinhaDeclarada?> linhas = Linhas(processo);
        linhas.Single(linha => linha!.ModalidadeCodigo == "LB_PPI")!.Destinos.Should().Equal("LB_Q", "LB_PCD", "LB_EP", "LI_PPI", "LI_Q", "LI_PCD", "LI_EP", "AC");
        linhas.Single(linha => linha!.ModalidadeCodigo == "LB_EP")!.Destinos.Should().Equal("LB_PPI", "LB_Q", "LB_PCD", "LI_PPI", "LI_Q", "LI_PCD", "LI_EP", "AC");
        Conferir(processo, linhas).Should().BeEmpty();
    }

    [Theory]
    [InlineData("psr")]
    [InlineData("medicina")]
    public void Conferir_OrdemAlterada_RecusaNaLinha(string processo)
    {
        List<LinhaDeclarada?> linhas = Linhas(processo);
        int indice = linhas.FindIndex(linha => linha!.ModalidadeCodigo == "LB_PPI");
        string?[] destinos = [.. linhas[indice]!.Destinos!];
        (destinos[0], destinos[1]) = (destinos[1], destinos[0]);
        linhas[indice] = new("LB_PPI", destinos);
        ConferirRecusa(Conferir(processo, linhas), $"preenchimentoDasVagas.quadroDeRemanejamento[{indice}].destinos");
    }

    [Theory]
    [InlineData("psr")]
    [InlineData("medicina")]
    public void Conferir_OrigemNova_NaoRecusa(string processo)
    {
        List<LinhaDeclarada?> linhas = Linhas(processo);
        linhas.Add(new("AC_PCD", ["AC"]));
        Conferir(processo, linhas).Should().BeEmpty();
    }

    [Theory]
    [InlineData("psr")]
    [InlineData("medicina")]
    public void Conferir_DestinoFinalRetirado_RecusaNaLinha(string processo)
    {
        List<LinhaDeclarada?> linhas = Linhas(processo);
        int indice = linhas.FindIndex(linha => linha!.ModalidadeCodigo == "LB_PPI");
        linhas[indice] = new("LB_PPI", [.. linhas[indice]!.Destinos!.SkipLast(1)]);
        ConferirRecusa(Conferir(processo, linhas), $"preenchimentoDasVagas.quadroDeRemanejamento[{indice}].destinos");
    }

    [Theory]
    [InlineData("psr")]
    [InlineData("medicina")]
    public void Conferir_OrigemAntigaAusente_RecusaNaLista(string processo)
    {
        List<LinhaDeclarada?> linhas = Linhas(processo);
        linhas.RemoveAll(linha => linha!.ModalidadeCodigo == "LB_PPI");
        ConferirRecusa(Conferir(processo, linhas), "preenchimentoDasVagas.quadroDeRemanejamento");
    }

    private static void ConferirRecusa(IReadOnlyList<FieldError> recusas, string campo)
    {
        recusas.Should().ContainSingle().Which.Field.Should().Be(campo);
        recusas[0].Error.Code.Should().Be(RetificacaoErrorCodes.RemanejamentoPublicadoAlterado);
    }

    private static IReadOnlyList<FieldError> Conferir(string processo, List<LinhaDeclarada?> linhas) =>
        ConferenciaDoRemanejamentoPublicado.Conferir(RemanejamentoAntigo(processo), new PreenchimentoDeclarado(null, null, null, null, linhas));

    private static List<LinhaDeclarada?> Linhas(string processo)
    {
        JsonNode exportacao = JsonNode.Parse(Ler(processo, "exportacao"))!;
        JsonNode ordem = exportacao["ordemDeRemanejamento"]!;
        string final = ordem["destinoFinalCodigo"]!.GetValue<string>();
        return [.. ordem["destinos"]!.AsArray().GroupBy(destino => destino!["modalidadeOrigemCodigo"]!.GetValue<string>())
            .Select(grupo => new LinhaDeclarada(grupo.Key, [.. grupo.Select(destino => destino!["modalidadeDestinoCodigo"]!.GetValue<string>()), final]))];
    }

    private static ConfiguracaoCascataRemanejamento RemanejamentoAntigo(string processo)
    {
        byte[] bytes = Ler(processo, "envelope");
        string hash = JsonNode.Parse(bytes)!["hashesEdital"]!["hashSha256"]!.GetValue<string>();
        DocumentoCongelado documento = new(bytes, "0.0.59", PerfilCanonicoV1.Instancia.Algoritmo, hash);
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"), documento, Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"), "usuario-ficticio", DateTimeOffset.UnixEpoch);
        Result<EnvelopeReidratado> resultado = new EnvelopeCodec().Reidratar(versao);
        resultado.IsSuccess.Should().BeTrue();
        return resultado.Value!.Configuracao.Vagas.Cascata!;
    }

    private static byte[] Ler(string processo, string tipo) => File.ReadAllBytes(Path.Combine(
        AppContext.BaseDirectory, "Canonicalization", "Fixtures", "historicos-prd", $"{processo}-publicado-em-producao.{tipo}.json"));
}
