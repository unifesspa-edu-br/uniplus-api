namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.DivulgacaoProvisoria;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class DetalheProvisorioDoCertameTests
{
    private readonly ICertameDivulgadoRepository _repositorio = Substitute.For<ICertameDivulgadoRepository>();

    [Theory]
    [InlineData(0, "https://uniplus-hml.unifesspa.edu.br/acervo")]
    [InlineData(0, "https://uniplus-acervo.unifesspa.edu.br")]
    [InlineData(1, "https://uniplus-hml.unifesspa.edu.br/acervo")]
    [InlineData(1, "https://uniplus-acervo.unifesspa.edu.br")]
    public async Task Handle_PorIdentificador_DevolveDetalheProvisorio(int indice, string enderecoBase)
    {
        string identificador = new[] { "psr-2027-edital-50", "medicina-2027-edital-51" }[indice];
        Result<CertamePublicadoDto> resultado = await ObterCertamePublicadoQueryHandler.Handle(
            new ObterCertamePublicadoPorIdentificadorQuery(identificador, new DateTimeOffset(2027, 1, 20, 0, 0, 0, TimeSpan.Zero)),
            _repositorio, Acervo(enderecoBase), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        ConferirDetalhe(resultado.Value!, indice, enderecoBase);
        await _repositorio.DidNotReceive().ObterParaLeituraPorIdentificadorAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(0, "50000000-2026-4000-8000-000000000001")]
    [InlineData(1, "51000000-2026-4000-8000-000000000001")]
    public async Task Handle_PorGuid_DevolveDetalheProvisorio(int indice, string id)
    {
        Result<CertamePublicadoDto> resultado = await ObterCertamePublicadoQueryHandler.Handle(
            new ObterCertamePublicadoQuery(Guid.Parse(id), new DateTimeOffset(2027, 1, 20, 0, 0, 0, TimeSpan.Zero)),
            _repositorio, Acervo("https://uniplus-acervo.unifesspa.edu.br"), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        ConferirDetalhe(resultado.Value!, indice, "https://uniplus-acervo.unifesspa.edu.br");
        await _repositorio.DidNotReceive().ObterParaLeituraAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_IdentificadorDesconhecido_ConsultaRepositorioENaoEncontra()
    {
        Result<CertamePublicadoDto> resultado = await ObterCertamePublicadoQueryHandler.Handle(
            new ObterCertamePublicadoPorIdentificadorQuery("desconhecido", DateTimeOffset.UnixEpoch),
            _repositorio, Acervo("https://acervo.example"), CancellationToken.None);
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
        await _repositorio.Received(1).ObterParaLeituraPorIdentificadorAsync("desconhecido", Arg.Any<CancellationToken>());
    }

    private static IEnderecoNoAcervoPublico Acervo(string enderecoBase)
    {
        IEnderecoNoAcervoPublico acervo = Substitute.For<IEnderecoNoAcervoPublico>();
        acervo.De(Arg.Any<string>()).Returns(c => new Uri($"{enderecoBase}/{c.Arg<string>()}"));
        return acervo;
    }

    private static void ConferirDetalhe(CertamePublicadoDto detalhe, int indice, string enderecoBase)
    {
        string[] ids = ["50000000-2026-4000-8000-000000000001", "51000000-2026-4000-8000-000000000001"];
        string[] identificadores = ["psr-2027-edital-50", "medicina-2027-edital-51"];
        string[] nomes = ["Processo Seletivo Regular - PSR/2027", "Processo Seletivo Regular para o curso de Medicina 2027"];
        detalhe.ProcessoSeletivoId.Should().Be(Guid.Parse(ids[indice]));
        detalhe.IdentificadorLegivel.Should().Be(identificadores[indice]);
        detalhe.Nome.Should().Be(nomes[indice]);
        detalhe.Situacao!.Codigo.Should().Be("EM_BREVE");
        detalhe.Vagas.Should().BeEmpty();
        detalhe.OpcoesDeCurso.Numero.Should().Be(indice == 0 ? 2 : 1);
        detalhe.ModalidadesOfertadas.Should().Equal("AC", "LB_PPI", "LB_Q", "LB_PCD", "LB_EP", "LI_PPI", "LI_Q", "LI_PCD", "LI_EP", "AC_PCD");
        ConferirPeriodo(detalhe, indice);
        ConferirEdital(detalhe, indice, enderecoBase);
    }

    private static void ConferirPeriodo(CertamePublicadoDto detalhe, int indice)
    {
        int dia = indice == 0 ? 11 : 16;
        string numero = indice == 0 ? "50/2026" : "51/2026";
        detalhe.Periodo.Should().Be(new PeriodoInscricaoCertameDto(numero,
            new DateTimeOffset(2026, 12, dia, 0, 0, 0, TimeSpan.FromHours(-3)),
            new DateTimeOffset(2027, 1, dia, 23, 59, 0, TimeSpan.FromHours(-3))));
    }

    private static void ConferirEdital(CertamePublicadoDto detalhe, int indice, string enderecoBase)
    {
        string[] chaves = ["editais/2026/ceps/edital/psr-2027/edital-50-2026.pdf", "editais/2026/ceps/edital/psr-medicina-2027/edital-51-2026.pdf"];
        string[] hashes = ["c90f5827a437e571218c46a950ded55a85ee450e23e7b1b5970e59ea387b8d83", "9254b2df98b6a7a61d2d1a3f09c76ec2616fc88977efac2b33ad786c78f1033e"];
        string prefixo = indice == 0 ? "50000000" : "51000000";
        Uri endereco = new($"{enderecoBase}/{chaves[indice]}");
        Guid ato = Guid.Parse($"{prefixo}-2026-4000-8000-000000000002");
        Guid documento = Guid.Parse($"{prefixo}-2026-4000-8000-000000000003");
        detalhe.DocumentoEdital.Should().Be(new DocumentoEditalCertameDto(documento, hashes[indice], endereco));
        detalhe.AtoCriadorId.Should().Be(ato);
        EditalPublicadoCertameDto edital = detalhe.EditaisPublicados.Should().ContainSingle().Subject;
        edital.AtoId.Should().Be(ato);
        edital.UrlDownload.Should().Be(endereco);
        edital.Documentos.Should().ContainSingle().Which.Should().Be(new DocumentoDoAtoCertameDto("principal",
            indice == 0 ? "edital-50-2026.pdf" : "edital-51-2026.pdf", "application/pdf", indice == 0 ? 950697 : 890299, hashes[indice], endereco));
    }
}
