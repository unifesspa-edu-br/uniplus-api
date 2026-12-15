namespace Unifesspa.UniPlus.Selecao.Application.Services.ComposicaoDasBancas;

/// <summary>
/// Resume a composição de várias bancas numa só leitura. A banca sem nenhuma linha de designação não aparece no
/// resultado: quem consulta entende que não há designação, rascunho nem integrante.
/// </summary>
public interface IConsultaDaComposicaoDasBancas
{
    Task<IReadOnlyDictionary<Guid, ResumoDaComposicaoDaBanca>> ResumirAsync(
        IReadOnlyCollection<Guid> bancaIds, DateTimeOffset instante, CancellationToken cancellationToken);
}
