namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Divulgacao;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.CertameDivulgadoDeTeste;

public sealed class PapeisDosAtosDivulgadosTests
{
    private const string JsonEsperado = """
        {"papeisPorAto":[{"atoId":"11111111-1111-1111-1111-111111111111","papel":{"codigo":"DEFINITIVO","rotulo":"Definitivo"}},{"atoId":"22222222-2222-2222-2222-222222222222","papel":{"codigo":"DEFINITIVO","rotulo":"Definitivo"}},{"atoId":"33333333-3333-3333-3333-333333333333","papel":null}]}
        """;

    [Fact]
    public async Task PapeisPorAto_PapelRegistrado_SerializaCodigoRotuloENulo()
    {
        Guid processo = Guid.NewGuid();
        Guid resultado = Guid.NewGuid();
        Guid aviso = Guid.NewGuid();
        CertameDivulgado divulgado = Divulgado(processo, Projecao(processo));
        divulgado.AbrirEntradaDoAto(Ato(resultado, PapelDaPublicacaoPrevista.Preliminar));
        divulgado.AbrirEntradaDoAto(Ato(aviso, null));
        Result<CertamePublicadoDto> leitura = await LerAsync(processo, divulgado);
        leitura.IsSuccess.Should().BeTrue(leitura.Error?.Message);
        string json = JsonSerializer.Serialize(new { leitura.Value!.PapeisPorAto }, ProjecaoDoCertamePublicado.OpcoesDoDocumento);
        using JsonDocument documento = JsonDocument.Parse(json);
        ConferirPapeis(documento, resultado);
    }

    private static void ConferirPapeis(JsonDocument documento, Guid resultado)
    {
        JsonElement[] papeis = [.. documento.RootElement.GetProperty("papeisPorAto").EnumerateArray()];
        papeis[0].GetProperty("atoId").GetGuid().Should().Be(resultado);
        papeis[0].GetProperty("papel").GetProperty("codigo").GetString().Should().Be("PRELIMINAR");
        papeis[0].GetProperty("papel").GetProperty("rotulo").GetString().Should().Be("Preliminar");
        papeis[1].GetProperty("papel").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task PapeisPorAto_ResultadoCorrecaoEAviso_CorrespondeAoContratoCompartilhado()
    {
        Guid processo = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        Guid original = Guid.Parse("11111111-1111-1111-1111-111111111111");
        Guid correcao = Guid.Parse("22222222-2222-2222-2222-222222222222");
        Guid aviso = Guid.Parse("33333333-3333-3333-3333-333333333333");
        CertameDivulgado divulgado = Divulgado(processo, Projecao(processo));
        divulgado.AbrirEntradaDoAto(Ato(original, PapelDaPublicacaoPrevista.Definitivo));
        divulgado.AbrirEntradaDoAto(new(correcao, null, "Errata", null, original, null, new DateOnly(2026, 1, 1)));
        divulgado.AbrirEntradaDoAto(Ato(aviso, null));
        Result<CertamePublicadoDto> leitura = await LerAsync(processo, divulgado);
        leitura.IsSuccess.Should().BeTrue(leitura.Error?.Message);
        string json = JsonSerializer.Serialize(new { leitura.Value!.PapeisPorAto }, ProjecaoDoCertamePublicado.OpcoesDoDocumento);
        JsonNode.DeepEquals(JsonNode.Parse(json), JsonNode.Parse(JsonEsperado)).Should().BeTrue();
    }

    [Fact]
    public async Task PapeisPorAto_SemRegistroDePapel_ServeNulo()
    {
        Guid processo = Guid.NewGuid();
        CertameDivulgado divulgado = Divulgado(processo, Projecao(processo));
        divulgado.AbrirEntradaDoAto(Ato(Guid.NewGuid(), null));
        Result<CertamePublicadoDto> leitura = await LerAsync(processo, divulgado);
        leitura.IsSuccess.Should().BeTrue(leitura.Error?.Message);
        leitura.Value!.PapeisPorAto.Should().ContainSingle().Which.Papel.Should().BeNull();
    }

    [Fact]
    public void Selo_MudaSomenteOPapel_MudaOSelo()
    {
        CertamePublicadoDto certame = Projecao(Guid.NewGuid());
        Guid ato = Guid.NewGuid();
        CertamePublicadoDto preliminar = certame with { PapeisPorAto = [new(ato, ProjecaoDoPapelDaPublicacao.De(PapelDaPublicacaoPrevista.Preliminar))] };
        CertamePublicadoDto definitivo = certame with { PapeisPorAto = [new(ato, ProjecaoDoPapelDaPublicacao.De(PapelDaPublicacaoPrevista.Definitivo))] };
        SeloDoCertamePublicado.De(preliminar).Should().NotBe(SeloDoCertamePublicado.De(definitivo));
    }

    private static AtoADivulgar Ato(Guid id, PapelDaPublicacaoPrevista? papel) =>
        new(id, null, "Ato", null, null, null, new DateOnly(2026, 1, 1), papel);

    private static Task<Result<CertamePublicadoDto>> LerAsync(Guid processo, CertameDivulgado divulgado)
    {
        ICertameDivulgadoRepository repositorio = Substitute.For<ICertameDivulgadoRepository>();
        repositorio.ObterParaLeituraAsync(processo, Arg.Any<CancellationToken>()).Returns(divulgado);
        return ObterCertamePublicadoQueryHandler.Handle(new ObterCertamePublicadoQuery(processo, Agora), repositorio, CancellationToken.None);
    }
}
