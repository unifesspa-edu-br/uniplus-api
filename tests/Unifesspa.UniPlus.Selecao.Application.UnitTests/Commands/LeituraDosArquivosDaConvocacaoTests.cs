namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static CenarioDoRascunhoDaConvocacao;

/// <summary>Os arquivos enviados na convocação, como a prévia do formulário os mostra.</summary>
public sealed class LeituraDosArquivosDaConvocacaoTests
{
    [Fact(DisplayName = "O arquivo verificado da mãe atende à exigência dela, e não à do irmão")]
    public async Task Previa_ArquivoDeUmaPessoa_AtendeSoAExigenciaDela()
    {
        CenarioDoEnvioNaConvocacao cenario = new("irmao");
        ArquivoDaApresentacao arquivo = cenario.ArquivoVerificado(cenario.Certidao, CenarioDoEnvioNaConvocacao.PessoaGuardada);

        IReadOnlyList<DocumentoDaInscricaoDto> documentos = await DocumentosAsync(cenario);

        DocumentoDaInscricaoDto daMae = Documento(documentos, cenario.Certidao, CenarioDoEnvioNaConvocacao.PessoaGuardada);
        daMae.Situacao.Codigo.Should().Be("SATISFEITA");
        daMae.Arquivos.Should().ContainSingle().Which.ArquivoId.Should().Be(arquivo.Id);
        DocumentoDaInscricaoDto doIrmao = Documento(documentos, cenario.Certidao, "irmao");
        doIrmao.Situacao.Codigo.Should().Be("PENDENTE");
        doIrmao.Arquivos.Should().BeEmpty();
    }

    [Theory(DisplayName = "Enviar e remover acompanham o prazo do formulário da chamada")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Previa_Prazo_DecideAsAcoes(bool dentroDoPrazo)
    {
        CenarioDoEnvioNaConvocacao cenario = new();
        cenario.ArquivoVerificado(cenario.Laudo);
        cenario.Convocacao.Agora = dentroDoPrazo ? Inicio.AddDays(2) : Fim.AddDays(1);

        DocumentoDaInscricaoDto laudo = Documento(await DocumentosAsync(cenario), cenario.Laudo);

        laudo.Acoes.PodeEnviarArquivo.Should().Be(dentroDoPrazo);
        laudo.Arquivos.Should().ContainSingle().Which.Acoes.PodeRemover.Should().Be(dentroDoPrazo);
    }

    [Fact(DisplayName = "A certidão da mãe declarada em outro formulário recebe arquivo no da chamada")]
    public async Task Previa_PessoaDeOutroFormulario_PodeEnviarArquivo()
    {
        CenarioDoEnvioNaConvocacao cenario = CenarioDoEnvioNaConvocacao.ComDependentesDeOutroFormulario();

        DocumentoDaInscricaoDto daMae = Documento(await DocumentosAsync(cenario), cenario.Certidao, CenarioDoEnvioNaConvocacao.PessoaGuardada);

        daMae.Acoes.PodeEnviarArquivo.Should().BeTrue();
    }

    [Fact(DisplayName = "O arquivo ainda não confirmado não aparece, e a exigência de outro formulário não recebe arquivo")]
    public async Task Previa_PendenteEOutroFormulario()
    {
        CenarioDoEnvioNaConvocacao cenario = new();
        cenario.ArquivoPendente();

        IReadOnlyList<DocumentoDaInscricaoDto> documentos = await DocumentosAsync(cenario);

        Documento(documentos, cenario.Laudo).Arquivos.Should().BeEmpty();
        Documento(documentos, cenario.Laudo).Situacao.Codigo.Should().Be("PENDENTE");
        Documento(documentos, cenario.DeOutroFormulario).Acoes.PodeEnviarArquivo.Should().BeFalse();
    }

    private static async Task<IReadOnlyList<DocumentoDaInscricaoDto>> DocumentosAsync(CenarioDoEnvioNaConvocacao cenario) =>
        [.. (await cenario.AvaliarNaTelaAsync()).Value!.Fases.SelectMany(static fase => fase.Documentos)];

    private static DocumentoDaInscricaoDto Documento(
        IReadOnlyList<DocumentoDaInscricaoDto> documentos, DocumentoExigido exigencia, string? pessoa = null) =>
        documentos.Single(d => d.ExigenciaId == exigencia.Id && d.OcorrenciaId == pessoa);
}
