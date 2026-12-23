namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

/// <param name="ComDecisaoDaHomologacao">Bancas com decisão por inscrição da homologação.</param>
/// <param name="ComPublicacao">Bancas que fizeram publicação.</param>
/// <param name="ComEnvioAoInepGravado">Bancas gravadas em envio ao INEP.</param>
/// <param name="EtapasComEnvioOuNotaDoInep">Identificadores de etapas com envio ao INEP ou nota importada, com ou sem banca gravada.</param>
/// <param name="ComRecursoEncaminhado">Bancas que receberam recurso para julgar, em qualquer encaminhamento, decidido ou não.</param>
public sealed record AtosDasBancas(IReadOnlySet<Guid> ComDecisaoDaHomologacao, IReadOnlySet<Guid> ComPublicacao,
    IReadOnlySet<Guid> ComEnvioAoInepGravado, IReadOnlySet<Guid> EtapasComEnvioOuNotaDoInep,
    IReadOnlySet<Guid> ComRecursoEncaminhado)
{
    public static AtosDasBancas Nenhum => new(new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>());
}
