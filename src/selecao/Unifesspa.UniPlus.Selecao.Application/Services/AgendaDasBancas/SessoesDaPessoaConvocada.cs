namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>As sessões da própria pessoa, cada uma com o nome da etapa do edital que a chamada segue e o link da entrevista aberto.</summary>
public sealed class SessoesDaPessoaConvocada(
    IAgendaDasBancasReader reader, ConfiguracaoVigenteDoProcesso configuracoes, ICifradorDeLinkDaSala cifrador,
    ToleranciaDaPessoaNaSessao tolerancias)
{
    /// <exception cref="InvalidOperationException">Uma versão não pôde ser lida, ou não tem a banca da sessão.</exception>
    internal async Task<IReadOnlyList<SessaoDaInscricaoDto>> ListarAsync(Guid processoId, Guid inscricaoId, CancellationToken cancellationToken)
    {
        IReadOnlyList<SessaoDaPessoaConvocada> lidas = await reader.ListarDaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, ConfiguracaoVigente> versoes = await ConfiguracaoDaBancaDoAto.VersoesDasChamadasAsync(
            configuracoes, processoId, lidas.Select(static sessao => sessao.VersaoConfiguracaoId), cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<SessaoMarcada, int?> minutos = await tolerancias
            .LerAsync(processoId, [.. lidas.Select(Marcada)], cancellationToken).ConfigureAwait(false);
        List<SessaoDaInscricaoDto> sessoes = [];
        foreach (SessaoDaPessoaConvocada sessao in lidas)
        {
            sessoes.Add(await ProjetarAsync(sessao, NomeDaEtapa(sessao, versoes), minutos[Marcada(sessao)], cancellationToken).ConfigureAwait(false));
        }

        return sessoes;
    }

    private static string NomeDaEtapa(SessaoDaPessoaConvocada sessao, IReadOnlyDictionary<Guid, ConfiguracaoVigente> versoes) =>
        BancaComSessoes.EtapaDaBanca(versoes[sessao.VersaoConfiguracaoId].Configuracao, sessao.BancaId)?.Nome
            ?? throw new InvalidOperationException("A versão que a chamada segue não tem a banca de uma das sessões.");

    private static SessaoMarcada Marcada(SessaoDaPessoaConvocada sessao) => new(sessao.BancaId, sessao.AgendadaEm);

    private async Task<SessaoDaInscricaoDto> ProjetarAsync(
        SessaoDaPessoaConvocada sessao, string etapa, int? tolerancia, CancellationToken cancellationToken)
    {
        string? link = sessao.LinkDaEntrevista is { } cifrado
            ? (await cifrador.DecifrarAsync(cifrado, cancellationToken).ConfigureAwait(false)).ParaTexto() : null;
        return new(etapa, sessao.IniciaEm, sessao.TerminaEm, CodigoComRotulo<FormaDaSessao>.De(sessao.Forma), link, sessao.Local, tolerancia);
    }
}
