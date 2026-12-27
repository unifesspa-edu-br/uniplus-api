namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Motivo registrado em um parecer publicado, ainda sem a descrição da versão da chamada.</summary>
public sealed record MotivoNoParecerPublicado(Guid MotivoId, IReadOnlyList<string> ItensDoEdital, string? Texto, ItemDoParecerPublicado? Documento = null)
{
    public override string ToString() => nameof(MotivoNoParecerPublicado);
}

/// <summary>Decisão publicada de uma banca.</summary>
public sealed record ParecerPublicadoDaInscricao(
    Guid? BancaId, bool Deferida, IReadOnlyList<MotivoNoParecerPublicado> Motivos,
    OrigemDoResultadoDaAvaliacao Origem = OrigemDoResultadoDaAvaliacao.Parecer)
{
    public override string ToString() => nameof(ParecerPublicadoDaInscricao);
}

/// <summary>Lê os pareceres publicados de uma inscrição em um ato original.</summary>
/// <remarks>Quem chama deve confirmar a titularidade da inscrição antes da leitura.</remarks>
public interface IPareceresPublicadosDaInscricao
{
    Task<IReadOnlyList<ParecerPublicadoDaInscricao>> ListarAsync(
        IReadOnlyList<ResultadoPublicadoDaAvaliacao> linhas, CancellationToken cancellationToken);
}
