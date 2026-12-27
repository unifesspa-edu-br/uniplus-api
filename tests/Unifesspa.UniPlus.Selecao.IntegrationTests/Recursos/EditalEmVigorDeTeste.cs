namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O edital do PSR publicado em produção. Nos cenários em que a versão gravada no banco não tem conteúdo, a leitura dela devolve
/// este edital.
/// </summary>
internal static class EditalEmVigorDeTeste
{
    internal static byte[] PublicadoEmProducao() => File.ReadAllBytes(Path.Join(
        AppContext.BaseDirectory, "Canonicalization", "Fixtures", "historicos-prd", "psr-publicado-em-producao.envelope.json"));

    /// <summary>Lê qualquer versão como o edital do PSR.</summary>
    internal static IRegistroCodecsEnvelope Psr() => Leitor(PublicadoEmProducao());

    /// <summary>Lê qualquer versão como o edital do PSR com as bancas de recursos informadas no resultado final.</summary>
    internal static IRegistroCodecsEnvelope PsrComBancas(params Guid[] bancas) =>
        Leitor(RecursoContraAClassificacaoDoPsr.ComBancasDeRecurso(PublicadoEmProducao(), bancas));

    private static IRegistroCodecsEnvelope Leitor(byte[] edital)
    {
        Result<EnvelopeReidratado> lido = new EnvelopeCodec().Reidratar(RecursoContraAClassificacaoDoPsr.Edital(Guid.CreateVersion7(), edital));
        lido.IsSuccess.Should().BeTrue();
        IRegistroCodecsEnvelope leitor = Substitute.For<IRegistroCodecsEnvelope>();
        leitor.LeAVersao(Arg.Any<string>()).Returns(true);
        leitor.Reidratar(Arg.Any<VersaoConfiguracao>()).Returns(lido);
        return leitor;
    }
}
