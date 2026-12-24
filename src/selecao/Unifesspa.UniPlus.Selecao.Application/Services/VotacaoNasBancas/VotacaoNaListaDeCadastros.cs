namespace Unifesspa.UniPlus.Selecao.Application.Services.VotacaoNasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

/// <summary>
/// Acrescenta a cada cadastro da página, na banca que decide por votação, a situação da votação, quantos votos faltam e se quem
/// consulta já votou. Os votos da página inteira se leem de uma vez, e sem o sentido.
/// </summary>
public sealed class VotacaoNaListaDeCadastros(IVotacoesDaAvaliacaoRepository votacoes, AutoriaDoAto autoria)
{
    internal async Task<IReadOnlyList<CadastroDaBancaDto>> AcrescentarAsync(LeitorDosCadastros leitor,
        IReadOnlyList<CadastroRecebido> cadastros, IReadOnlyDictionary<Guid, ConfiguracaoVigente> versoes,
        IReadOnlyList<CadastroDaBancaDto> itens, CancellationToken cancellationToken)
    {
        CadastroRecebido[] comVotacao = [.. cadastros.Where(cadastro => leitor.DecidePorVotacao(cadastro.Encaminhamento))];
        if (comVotacao.Length == 0) return itens;

        IReadOnlyDictionary<Guid, VotacoesDaAvaliacao> lidas = await votacoes.ListarParaContarAsync(
            [.. comVotacao.Select(static cadastro => cadastro.Avaliacao.Id)], cancellationToken).ConfigureAwait(false);
        PessoaDaBanca pessoa = autoria.Autora();
        Dictionary<Guid, VotacaoNaListaDto> resumos = comVotacao.ToDictionary(static cadastro => cadastro.Avaliacao.Id,
            cadastro => Resumir(lidas[cadastro.Avaliacao.Id], cadastro, Regra(versoes, leitor, cadastro), pessoa));
        return [.. itens.Select(item => resumos.TryGetValue(item.AvaliacaoId, out VotacaoNaListaDto? resumo)
            ? item with { Votacao = resumo }
            : item)];
    }

    private static RegraDeDeliberacao Regra(
        IReadOnlyDictionary<Guid, ConfiguracaoVigente> versoes, LeitorDosCadastros leitor, CadastroRecebido cadastro) =>
        BancaQueAnalisaCadastros
            .QueAnalisa(versoes[cadastro.Encaminhamento.VersaoConfiguracaoId].Configuracao, leitor.BancaId)!
            .RegraDeDeliberacao!;

    private static VotacaoNaListaDto Resumir(
        VotacoesDaAvaliacao votacoes, CadastroRecebido cadastro, RegraDeDeliberacao regra, PessoaDaBanca pessoa) => new(
        CodigoComRotulo<SituacaoDaVotacao>.De(votacoes.SituacaoCom(cadastro.Avaliacao.ParecerVigenteId is not null)),
        votacoes.Faltam(regra),
        votacoes.VotoDe(pessoa) is not null);
}
