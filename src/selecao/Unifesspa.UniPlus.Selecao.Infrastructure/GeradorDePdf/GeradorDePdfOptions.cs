namespace Unifesspa.UniPlus.Selecao.Infrastructure.GeradorDePdf;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Configuração do serviço que gera PDF. O serviço é opcional: sem <see cref="Endereco"/>, a API sobe e a geração falha ao
/// ser usada. Toda duração se escreve como <c>hh:mm:ss</c>.
/// </summary>
public sealed class GeradorDePdfOptions
{
    public const string SectionName = "GeradorDePdf";

    /// <summary>O serviço conta 16 MB em base decimal e aplica o limite ao corpo inteiro do pedido.</summary>
    internal const int TamanhoAceitoPeloServicoEmBytes = 16_000_000;

    internal const int RepeticoesPermitidas = 3;

    // Menor que o limite de um documento a publicar: quem assina o PDF acrescenta bytes a ele.
    internal const long TamanhoPadraoDoPdfEmBytes = 18 * 1024 * 1024;

    /// <summary>
    /// O serviço desiste de cada pedido em 180 segundos. Com o mesmo limite aqui, a conversão demorada termina como tempo
    /// esgotado, sem ser repetida.
    /// </summary>
    internal static readonly TimeSpan TempoLimiteDoServico = TimeSpan.FromSeconds(180);

    internal static readonly TimeSpan TempoTotalPermitido = TimeSpan.FromMinutes(10);

    internal static readonly TimeSpan EsperaPermitida = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan UmSegundo = TimeSpan.FromSeconds(1);

    /// <summary>Endereço base do serviço, sem o caminho da conversão. Ausente ou em branco, o serviço está desligado.</summary>
    public string? Endereco { get; init; }

    /// <summary>Tempo limite de cada envio ao serviço, até ele começar a responder.</summary>
    public TimeSpan TempoPorTentativa { get; init; } = TempoLimiteDoServico;

    /// <summary>Tempo limite da geração inteira, com as repetições, as esperas e a leitura do PDF.</summary>
    public TimeSpan TempoTotal { get; init; } = TimeSpan.FromMinutes(6);

    public int MaximoDeRepeticoes { get; init; } = 2;

    /// <summary>Espera antes da primeira repetição; as seguintes crescem a partir dela.</summary>
    public TimeSpan EsperaAntesDeRepetir { get; init; } = TimeSpan.FromSeconds(2);

    public int TamanhoMaximoDoPedidoEmBytes { get; init; } = TamanhoAceitoPeloServicoEmBytes;

    /// <summary>Tamanho máximo do PDF recebido, limitado ao que um documento a publicar pode ter.</summary>
    public long TamanhoMaximoDoPdfEmBytes { get; init; } = TamanhoPadraoDoPdfEmBytes;

    internal bool TemEndereco => !string.IsNullOrWhiteSpace(Endereco);

    internal static bool EnderecoEhValido(GeradorDePdfOptions opcoes) =>
        !opcoes.TemEndereco || ConexaoComServicoExterno.EnderecoHttpAbsoluto(opcoes.Endereco);

    internal static bool TemposSaoValidos(GeradorDePdfOptions opcoes) =>
        opcoes.TempoPorTentativa >= UmSegundo
        && opcoes.TempoPorTentativa <= TempoLimiteDoServico
        && opcoes.TempoTotal >= opcoes.TempoPorTentativa
        && opcoes.TempoTotal <= TempoTotalPermitido;

    internal static bool RepeticaoEhValida(GeradorDePdfOptions opcoes) =>
        opcoes.MaximoDeRepeticoes is >= 1 and <= RepeticoesPermitidas
        && opcoes.EsperaAntesDeRepetir >= TimeSpan.Zero
        && opcoes.EsperaAntesDeRepetir <= EsperaPermitida;

    internal static bool TamanhosSaoValidos(GeradorDePdfOptions opcoes) =>
        opcoes.TamanhoMaximoDoPedidoEmBytes is >= 1 and <= TamanhoAceitoPeloServicoEmBytes
        && opcoes.TamanhoMaximoDoPdfEmBytes is >= 1 and <= DocumentoAPublicar.TamanhoMaximoBytes;
}
