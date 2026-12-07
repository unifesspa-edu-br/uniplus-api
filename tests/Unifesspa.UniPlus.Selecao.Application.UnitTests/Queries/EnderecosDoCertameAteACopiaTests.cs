namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.CertameDivulgadoDeTeste;

/// <summary>
/// O endereço dos documentos do certame só chega ao público quando a cópia ao acervo termina.
/// </summary>
public sealed class EnderecosDoCertameAteACopiaTests
{
    private const string EnderecoDoEdital = "https://acervo.teste/abertura.pdf";

    [Fact(DisplayName = "Antes da cópia o edital da versão é servido sem endereço, e o ato criador aparece como entrada pendente")]
    public async Task Detalhe_AntesDaCopia_EditalSemEndereco()
    {
        (Guid processoId, CertameDivulgado divulgado, CertamePublicadoDto projecao) = Cenario();
        divulgado.AbrirEntradaDoAto(Ato(projecao.AtoCriadorId, 1));

        CertamePublicadoDto servido = await LerAsync(processoId, divulgado);

        servido.DocumentoEdital.UrlDownload.Should().BeNull();
        servido.EditaisPublicados.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new EditalPublicadoCertameDto(projecao.AtoCriadorId, null, []));
    }

    [Fact]
    public async Task Detalhe_AntesDaCopia_ServeEnderecoDoModelo()
    {
        Guid processoId = Guid.CreateVersion7();
        ModeloDocumentalCertameDto modelo = new("Declaração", [new(CodigoComRotulo<FormatoDoArquivoDoModelo>.De(FormatoDoArquivoDoModelo.Pdf), 123, new Uri("https://acervo.teste/modelos/a"))]);
        CertamePublicadoDto projecao = Projecao(processoId) with
        {
            DocumentosExigidos = [new("Identidade", CodigoComRotulo<Aplicabilidade>.De(Aplicabilidade.Geral), true, new FormatosAceitosCertameDto(true, null), null, null, modelo)],
        };
        CertameDivulgado divulgado = Divulgado(processoId, projecao);
        divulgado.AbrirEntradaDoAto(Ato(projecao.AtoCriadorId, 1));

        CertamePublicadoDto servido = await LerAsync(processoId, divulgado);

        servido.DocumentoEdital.UrlDownload.Should().BeNull();
        servido.DocumentosExigidos.Single().Modelo!.Arquivos.Single().UrlDownload.Should().Be(modelo.Arquivos[0].UrlDownload);
    }

    [Fact(DisplayName = "Depois da cópia o edital da versão e o da entrada do ato trazem o endereço")]
    public async Task Detalhe_DepoisDaCopia_EditalComEndereco()
    {
        (Guid processoId, CertameDivulgado divulgado, CertamePublicadoDto projecao) = Cenario();
        divulgado.AbrirEntradaDoAto(Ato(projecao.AtoCriadorId, 1));
        divulgado.RegistrarEnderecos(projecao.AtoCriadorId, EnderecoDoEdital, []);

        CertamePublicadoDto servido = await LerAsync(processoId, divulgado);

        servido.DocumentoEdital.UrlDownload.Should().Be(projecao.DocumentoEdital.UrlDownload);
        servido.EditaisPublicados.Should().ContainSingle().Which.UrlDownload!.OriginalString.Should().Be(EnderecoDoEdital);
    }

    [Fact(DisplayName = "A cópia de um ato que não criou a versão vigente não libera o endereço do edital da versão")]
    public async Task Detalhe_CopiaDeOutroAto_MantemOEditalDaVersaoSemEndereco()
    {
        (Guid processoId, CertameDivulgado divulgado, CertamePublicadoDto projecao) = Cenario();
        Guid aviso = Guid.CreateVersion7();
        divulgado.AbrirEntradaDoAto(Ato(projecao.AtoCriadorId, 1));
        divulgado.AbrirEntradaDoAto(Ato(aviso, null));
        divulgado.RegistrarEnderecos(aviso, "https://acervo.teste/aviso.pdf", []);

        CertamePublicadoDto servido = await LerAsync(processoId, divulgado);

        servido.DocumentoEdital.UrlDownload.Should().BeNull();
        servido.EditaisPublicados!.Single(e => e.AtoId == aviso).UrlDownload.Should().NotBeNull();
    }

    [Fact(DisplayName = "O selo do detalhe muda quando o endereço do edital chega")]
    public async Task Selo_MudaQuandoOEnderecoChega()
    {
        (Guid processoId, CertameDivulgado divulgado, CertamePublicadoDto projecao) = Cenario();
        divulgado.AbrirEntradaDoAto(Ato(projecao.AtoCriadorId, 1));
        string antes = SeloDoCertamePublicado.De(await LerAsync(processoId, divulgado));

        divulgado.RegistrarEnderecos(projecao.AtoCriadorId, EnderecoDoEdital, []);
        string depois = SeloDoCertamePublicado.De(await LerAsync(processoId, divulgado));

        depois.Should().NotBe(antes);
    }

    [Theory(DisplayName = "A leitura pública entrega a correção direta mesmo antes da cópia ao acervo")]
    [InlineData(2, "RETIFICACAO", "Retificação")]
    [InlineData(null, "ERRATA", "Errata")]
    public async Task Detalhe_AtoCorrigido_EntregaCorrecao(int? versao, string codigo, string rotulo)
    {
        (Guid processoId, CertameDivulgado divulgado, CertamePublicadoDto projecao) = Cenario();
        Guid corretor = Guid.CreateVersion7();
        divulgado.AbrirEntradaDoAto(Ato(projecao.AtoCriadorId, 1));
        divulgado.AbrirEntradaDoAto(new(corretor, versao, "Correção", "2", projecao.AtoCriadorId, null, new DateOnly(2026, 12, 10)));
        CertamePublicadoDto servido = await LerAsync(processoId, divulgado);
        EditalPublicadoCertameDto corrigido = servido.EditaisPublicados!.Single(e => e.AtoId == projecao.AtoCriadorId);
        corrigido.UrlDownload.Should().BeNull();
        corrigido.CorrigidaPor.Should().BeEquivalentTo(new { AtoId = corretor, TipoNome = "Correção", Numero = "2", Natureza = new { Codigo = codigo, Rotulo = rotulo } });
        corrigido.SubstituidaPor.Should().BeNull();
        servido.EditaisPublicados!.Single(e => e.AtoId == corretor).CorrigidaPor.Should().BeNull();
    }

    [Fact(DisplayName = "A leitura pública entrega a publicação substituta e mantém nulas as marcas do novo ato")]
    public async Task Detalhe_PublicacaoSubstituida_EntregaSubstituicao()
    {
        (Guid processoId, CertameDivulgado divulgado, CertamePublicadoDto projecao) = Cenario();
        Guid substituto = Guid.CreateVersion7();
        divulgado.AbrirEntradaDoAto(Ato(projecao.AtoCriadorId, 1));
        divulgado.AbrirEntradaDoAto(new(substituto, null, "Resultado", "2", null, projecao.AtoCriadorId, new DateOnly(2026, 12, 10)));
        CertamePublicadoDto servido = await LerAsync(processoId, divulgado);
        EditalPublicadoCertameDto anterior = servido.EditaisPublicados!.Single(e => e.AtoId == projecao.AtoCriadorId);
        anterior.SubstituidaPor.Should().BeEquivalentTo(new { AtoId = substituto, TipoNome = "Resultado", Numero = "2", DataDoAto = new DateOnly(2026, 12, 10) });
        anterior.CorrigidaPor.Should().BeNull();
        servido.EditaisPublicados!.Single(e => e.AtoId == substituto).SubstituidaPor.Should().BeNull();
    }

    [Fact(DisplayName = "O selo muda quando a substituição muda mesmo que a entrada do substituto tenha endereço ilegível")]
    public async Task Selo_SubstituicaoComEnderecoIlegivel_Muda()
    {
        (Guid processoId, CertameDivulgado divulgado, CertamePublicadoDto projecao) = Cenario();
        Guid corretor = Guid.CreateVersion7();
        divulgado.AbrirEntradaDoAto(Ato(projecao.AtoCriadorId, 1));
        divulgado.AbrirEntradaDoAto(Ato(corretor, null));
        divulgado.RegistrarEnderecos(corretor, "inválido", []);
        CertamePublicadoDto antes = await LerAsync(processoId, divulgado);
        EditalPublicadoCertameDto edital = antes.EditaisPublicados!.Single();
        CertamePublicadoDto depois = antes with { EditaisPublicados = [edital with { SubstituidaPor = new(corretor, "Resultado", null, new DateOnly(2026, 12, 10)) }] };
        SeloDoCertamePublicado.De(depois).Should().NotBe(SeloDoCertamePublicado.De(antes));
    }

    [Fact(DisplayName = "O selo muda quando a correção ou apenas sua natureza muda")]
    public async Task Selo_CorrecaoENatureza_Muda()
    {
        (Guid processoId, CertameDivulgado divulgado, CertamePublicadoDto projecao) = Cenario();
        divulgado.AbrirEntradaDoAto(Ato(projecao.AtoCriadorId, 1));
        CertamePublicadoDto antes = await LerAsync(processoId, divulgado);
        EditalPublicadoCertameDto edital = antes.EditaisPublicados!.Single();
        CorrecaoDaPublicacaoDto correcao = new(Guid.CreateVersion7(), "Aviso", "2", CodigoComRotulo<NaturezaDaCorrecao>.De(NaturezaDaCorrecao.Errata));
        CertamePublicadoDto corrigido = antes with { EditaisPublicados = [edital with { CorrigidaPor = correcao }] };
        CertamePublicadoDto retificado = antes with { EditaisPublicados = [edital with { CorrigidaPor = correcao with { Natureza = CodigoComRotulo<NaturezaDaCorrecao>.De(NaturezaDaCorrecao.Retificacao) } }] };
        SeloDoCertamePublicado.De(corrigido).Should().NotBe(SeloDoCertamePublicado.De(antes));
        SeloDoCertamePublicado.De(retificado).Should().NotBe(SeloDoCertamePublicado.De(corrigido));
    }

    private static (Guid ProcessoId, CertameDivulgado Divulgado, CertamePublicadoDto Projecao) Cenario()
    {
        Guid processoId = Guid.CreateVersion7();
        CertamePublicadoDto projecao = Projecao(processoId);
        return (processoId, Divulgado(processoId, projecao), projecao);
    }

    private static async Task<CertamePublicadoDto> LerAsync(Guid processoId, CertameDivulgado divulgado)
    {
        ICertameDivulgadoRepository repository = Substitute.For<ICertameDivulgadoRepository>();
        repository.ObterParaLeituraAsync(processoId, Arg.Any<CancellationToken>()).Returns(divulgado);

        Result<CertamePublicadoDto> resultado = await ObterCertamePublicadoQueryHandler.Handle(
            new ObterCertamePublicadoQuery(processoId, Agora), repository, Substitute.For<IEnderecoNoAcervoPublico>(), CancellationToken.None);

        return resultado.Value!;
    }
}
