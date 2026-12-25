namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;

public sealed class EnviosDasInscricoesTests
{
    private static readonly DateTimeOffset Instante = new(2027, 2, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Inscricao = Guid.CreateVersion7();
    private static readonly Guid Convocacao = Guid.CreateVersion7();

    [Fact(DisplayName = "Os comprovantes da convocação são só os da inscrição e da convocação pedidas, sem o da própria inscrição")]
    public void ComprovantesDaConvocacao_SoOsDaInscricaoNaConvocacao()
    {
        ComprovanteDoEnvio daConvocacao = Comprovante(Inscricao, Convocacao);
        EnviosDasInscricoes envios = new([],
        [
            daConvocacao,
            Comprovante(Inscricao, null),
            Comprovante(Inscricao, Guid.CreateVersion7()),
            Comprovante(Guid.CreateVersion7(), Convocacao),
        ]);

        envios.ComprovantesDaConvocacao(Inscricao, Convocacao).Should().Equal(daConvocacao);
    }

    private static ComprovanteDoEnvio Comprovante(Guid inscricao, Guid? convocacao) =>
        new(Guid.CreateVersion7(), inscricao, convocacao, convocacao is null ? null : "HABILITACAO", Instante, Vinculo: null);
}
