namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Monta o e-mail do aviso com os dados atuais da sessão.</summary>
public sealed class MontagemDoAvisoDaSessao(
    ICertameDivulgadoRepository certames, ToleranciaDaPessoaNaSessao tolerancias, IOptions<AvisoDaSessaoOptions> opcoes)
{
    internal async Task<EnviarEmail> MontarAsync(
        Guid mensagemId, ParticipacaoParaAvisar participacao, Email destinatario, bool ehAlteracao, CancellationToken cancellationToken)
    {
        DadosDoAvisoDaSessao dados = await DadosAsync(participacao, ehAlteracao, cancellationToken).ConfigureAwait(false);
        return EnviarEmail.Para(mensagemId, destinatario, dados.Motivo.Assunto, RedacaoDoAvisoDaSessao.CorpoEmTexto(dados),
            RedacaoDoAvisoDaSessao.CorpoEmHtml(dados), dados.Motivo.Finalidade);
    }

    private async Task<DadosDoAvisoDaSessao> DadosAsync(ParticipacaoParaAvisar participacao, bool ehAlteracao, CancellationToken cancellationToken)
    {
        SessaoParaAvisar sessao = participacao.Sessao;
        SessaoMarcada marcada = new(sessao.BancaId, sessao.AgendadaEm);
        IReadOnlyDictionary<SessaoMarcada, int?> minutos = await tolerancias
            .LerAsync(sessao.ProcessoSeletivoId, [marcada], cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, string> nomes = await certames
            .ObterNomesAsync([sessao.ProcessoSeletivoId], cancellationToken).ConfigureAwait(false);
        MotivoDoAvisoDaSessao motivo = ehAlteracao ? TextosDoAvisoDaSessao.Alterada : TextosDoAvisoDaSessao.Agendada;
        return new(motivo, sessao.Forma, sessao.IniciaEm, sessao.TerminaEm, minutos[marcada],
            nomes.GetValueOrDefault(sessao.ProcessoSeletivoId), opcoes.Value.EnderecoDosAgendamentos);
    }
}
