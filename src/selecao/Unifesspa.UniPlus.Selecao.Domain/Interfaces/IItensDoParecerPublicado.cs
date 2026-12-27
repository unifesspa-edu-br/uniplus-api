namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

/// <summary>A decisão de um parecer publicado sobre um documento do cadastro.</summary>
/// <param name="ExigenciaId">A exigência de documento decidida.</param>
/// <param name="OcorrenciaId">A pessoa da família; nula quando a exigência é da própria pessoa candidata.</param>
/// <param name="Conteudo">A decisão decifrada.</param>
public sealed record ItemDoParecerPublicado(Guid ExigenciaId, string? OcorrenciaId, ConteudoDoItemDoParecer Conteudo)
{
    public override string ToString() => nameof(ItemDoParecerPublicado);
}

/// <summary>Lê as decisões por documento de um parecer que sustenta um resultado publicado.</summary>
public interface IItensDoParecerPublicado
{
    /// <summary>Todas as decisões do parecer, decifradas; vazio quando nenhum resultado publicado o cita.</summary>
    /// <remarks>
    /// O conteúdo é dado pessoal sensível. A leitura não confere de quem é o parecer: quem chama só a faz depois de autorizar o
    /// acesso à própria inscrição e com o parecer lido do resultado publicado dela. O que volta não vai para log nem para evento.
    /// </remarks>
    Task<IReadOnlyList<ItemDoParecerPublicado>> ListarAsync(Guid parecerId, CancellationToken cancellationToken);
}
