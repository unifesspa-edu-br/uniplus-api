namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Lê o que o documento cita do catálogo de regras e do cadastro de tipos de ato: cada regra pelo código e pela versão, os dados do
/// candidato (o vocabulário do desempate por condição e os dados que a coleta cita, de uma só leitura do catálogo), as versões de
/// termo e os tipos de ato com versão vigente no dia da leitura.
/// </summary>
public sealed class LeituraDosCadastrosDoCatalogoCitados(
    IRegraCatalogoReader regras,
    ITipoAtoPublicadoReader tiposDeAto,
    LeituraDosDadosDoCandidatoCitados dadosDoCandidato,
    LeituraDasVersoesDeTermoCitadas versoesDeTermo)
{
    internal async Task<CadastrosDoCatalogoCitados> LerAsync(CodigosCitadosPorCadastro codigos, DateOnly dia, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<(string Codigo, string Versao), RegraDoCatalogoCitada> regrasLidas = await LerRegrasAsync(codigos.Regras, cancellationToken).ConfigureAwait(false);
        DadosDoCandidatoLidos dados = await dadosDoCandidato.LerAsync(codigos, cancellationToken).ConfigureAwait(false);

        return new()
        {
            Regras = regrasLidas,
            DadosDoDesempate = dados.DadosDoDesempate,
            DadosDoCandidato = dados.DadosDaColeta,
            DadosParaOpcoes = dados.DadosParaOpcoes,
            VersoesDeTermo = await versoesDeTermo.LerAsync(codigos.VersoesDeTermo, cancellationToken).ConfigureAwait(false),
            TiposDeAto = await TiposDeAtoAsync(codigos.TiposDeAto, dia, cancellationToken).ConfigureAwait(false),
        };
    }

    internal async Task<IReadOnlyDictionary<(string Codigo, string Versao), RegraDoCatalogoCitada>> LerRegrasAsync(
        IReadOnlyList<(string Codigo, string Versao)> citadas, CancellationToken cancellationToken) =>
        citadas.Count == 0
            ? new Dictionary<(string Codigo, string Versao), RegraDoCatalogoCitada>()
            : (await regras.ListarPorReferenciasAsync(citadas, cancellationToken).ConfigureAwait(false))
                .ToDictionary(static regra => (regra.Codigo, regra.Versao), static regra => new RegraDoCatalogoCitada(regra.Tipo, regra.Referencia(), regra.DeclaracaoDaRegra));

    private async Task<HashSet<string>> TiposDeAtoAsync(IReadOnlyList<string> codigos, DateOnly dia, CancellationToken cancellationToken) =>
        codigos.Count == 0
            ? []
            : [.. (await tiposDeAto.ListarVigentesAsync(codigos, dia, cancellationToken).ConfigureAwait(false)).Select(static tipo => tipo.Codigo)];
}
