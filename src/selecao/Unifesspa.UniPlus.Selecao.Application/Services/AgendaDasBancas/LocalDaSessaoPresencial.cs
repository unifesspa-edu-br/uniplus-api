namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Escolhe o local da sessão presencial pedida sem local: o do cadastro da banca e, sem ele, o que o edital declara na versão que rege a
/// chamada. A sessão guarda o local escolhido, e o que mudar depois no cadastro não a altera.
/// </summary>
public sealed class LocalDaSessaoPresencial(ICadastroDaBancaRepository cadastros, ConfiguracaoVigenteDoProcesso configuracoes)
{
    /// <summary>O pedido com o local que vale. O que já traz o local, ou não é de sessão presencial, volta como veio.</summary>
    internal async Task<SessaoPedida> CompletarAsync(SessaoPedida pedida, FormaDaSessao? forma, BancaNaChamada banca,
        Guid versaoConfiguracaoId, CancellationToken cancellationToken)
    {
        if (forma != FormaDaSessao.Presencial || pedida.Local is not null)
        {
            return pedida;
        }

        string? local = await DoCadastroAsync(banca, cancellationToken).ConfigureAwait(false)
            ?? await DoEditalAsync(banca, versaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        return new(pedida.Periodo, local);
    }

    private async Task<string?> DoCadastroAsync(BancaNaChamada banca, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, CadastroNaRevisao> lidos = await cadastros
            .ListarParaLeituraAsync(banca.ProcessoSeletivoId, [banca.BancaId], cancellationToken).ConfigureAwait(false);
        return lidos.GetValueOrDefault(banca.BancaId)?.Cadastro.Local;
    }

    private async Task<string?> DoEditalAsync(BancaNaChamada banca, Guid versaoConfiguracaoId, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, ConfiguracaoVigente> versoes = await ConfiguracaoDaBancaDoAto
            .VersoesDasChamadasAsync(configuracoes, banca.ProcessoSeletivoId, [versaoConfiguracaoId], cancellationToken).ConfigureAwait(false);
        return BancaComSessoes.NaConfiguracao(versoes[versaoConfiguracaoId].Configuracao, banca.BancaId)?.Sessao?.Local;
    }
}
