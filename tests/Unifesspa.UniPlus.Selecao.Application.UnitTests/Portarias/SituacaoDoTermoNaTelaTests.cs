namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Portarias;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class SituacaoDoTermoNaTelaTests
{
    private static readonly DateTimeOffset Agora = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(SituacaoDoArquivoDoCandidato.EmVerificacao, SituacaoDoArquivoDoCandidato.EmVerificacao)]
    [InlineData(SituacaoDoArquivoDoCandidato.Verificado, SituacaoDoArquivoDoCandidato.Verificado)]
    [InlineData(SituacaoDoArquivoDoCandidato.Recusado, SituacaoDoArquivoDoCandidato.Recusado)]
    [InlineData(SituacaoDoArquivoDoCandidato.ReenvioNecessario, SituacaoDoArquivoDoCandidato.Recusado)]
    public void De_TermoComSituacaoExibida_DevolveCodigoERotuloDeclarados(
        SituacaoDoArquivoDoCandidato situacao, SituacaoDoArquivoDoCandidato exibida)
    {
        CodigoComRotulo<SituacaoDoArquivoDoCandidato> esperado = CodigoComRotulo<SituacaoDoArquivoDoCandidato>.De(exibida);
        SituacaoDoTermoDto? resultado = SituacaoDoTermoNaTela.De(Termo(situacao));

        resultado.Should().NotBeNull();
        (resultado!.Codigo, resultado.Rotulo).Should().Be((esperado.Codigo, esperado.Rotulo));
    }

    [Fact]
    public void De_TermoAusenteOuPendente_DevolveNulo()
    {
        SituacaoDoTermoNaTela.De(null).Should().BeNull();
        SituacaoDoTermoNaTela.De(Termo(SituacaoDoArquivoDoCandidato.Pendente)).Should().BeNull();
    }

    private static TermoAssinadoDaBanca Termo(SituacaoDoArquivoDoCandidato situacao)
    {
        Guid portaria = Guid.NewGuid();
        PessoaDaBanca pessoa = new("emissor", "conta");
        TermoAssinadoDaBanca termo = TermoAssinadoDaBanca.IniciarPendente(new(Guid.NewGuid(), portaria, 100, Agora.AddHours(1), pessoa)).Value!;
        if (situacao == SituacaoDoArquivoDoCandidato.Pendente) return termo;
        termo.EnviarParaVerificacao(portaria, pessoa, "etiqueta", Agora).IsSuccess.Should().BeTrue();
        if (situacao == SituacaoDoArquivoDoCandidato.Verificado)
            termo.RegistrarVerificado(100, new string('a', 64), Agora, termo.ChaveDefinitivaPrevista).Should().BeTrue();
        if (situacao == SituacaoDoArquivoDoCandidato.Recusado)
            termo.RegistrarRecusa(MotivoDeRecusaDoArquivo.PdfComSenha, Agora).Should().BeTrue();
        if (situacao == SituacaoDoArquivoDoCandidato.ReenvioNecessario)
            termo.RegistrarReenvioNecessario().Should().BeTrue();
        return termo;
    }
}
