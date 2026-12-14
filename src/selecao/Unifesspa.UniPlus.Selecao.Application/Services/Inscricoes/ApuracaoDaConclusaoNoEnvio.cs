namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Abstractions;

using Domain.Entities;
using Domain.Enums;
using Domain.ProcessosSeletivos.Formularios;

public sealed class ApuracaoDaConclusaoNoEnvio(IEnviosDeFormulario envios, IConclusoesDeFase conclusoes)
{
    public async Task RegistrarAsync(
        EnvioConferido envio, IReadOnlyCollection<CodigoDoFormulario> formulariosDoEnvio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(envio);
        EnvioPreparado pedido = envio.Entrada.Pedido;
        Inscricao inscricao = pedido.Inscricao;
        IReadOnlyList<EnvioDeFormulario> anteriores = await envios.PorInscricaoAsync(
            inscricao.ProcessoSeletivoId, inscricao.Id, cancellationToken).ConfigureAwait(false);
        foreach (FaseCronograma fase in pedido.Contexto.Configuracao.Fases)
        {
            CodigoDoFormulario[] obrigatorios = [.. formulariosDoEnvio.Where(c =>
                envio.Admitidas.Formularios.FaseDoFormulario(c.Valor) == fase.Chave.Valor)];
            if (!CumpreAFaseComEsteEnvio(obrigatorios, EnviosDaFase.Da(fase.Chave.Valor, anteriores))) continue;
            await conclusoes.AdicionarSeAusenteAsync(inscricao.Id, fase.Chave,
                new ConclusaoDeFase(inscricao.Formulario.VersaoFormularioId, pedido.Instante, OrigemDaConclusaoDeFase.Envio), cancellationToken).ConfigureAwait(false);
        }
    }

    internal static bool CumpreAFaseComEsteEnvio(IReadOnlyCollection<CodigoDoFormulario> obrigatoriosEnviados, IReadOnlyList<EnvioDeFormulario> anterioresDaFase) =>
        obrigatoriosEnviados.Count > 0 && EnviosDaFase.Codigos(obrigatoriosEnviados, anterioresDaFase).Count < obrigatoriosEnviados.Count;
}
