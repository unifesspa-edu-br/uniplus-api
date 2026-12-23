namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Abre um cadastro para quem o avalia ou conduz a banca. O que não existe, o de outra banca e o que a pessoa não pode abrir têm a mesma
/// recusa. A consulta da avaliação da inscrição é decidida e registrada antes de ler o que o cadastro traz.
/// </summary>
public sealed class AberturaDoCadastro(ICadastrosDaBancaReader reader, IVerificadorDeAcesso verificador,
    ConfiguracaoVigenteDoProcesso configuracoes, ProjecaoDosCadastros projecao, ConteudoLidoPelaBanca conteudos)
{
    internal async Task<Result<CadastroAbertoDto>> AbrirAsync(ObterCadastroDaBancaQuery query, LeitorDosCadastros leitor, CancellationToken cancellationToken)
    {
        CadastroRecebido? cadastro = await reader.ObterAsync(leitor.Visiveis, query.AvaliacaoId, cancellationToken).ConfigureAwait(false);
        if (cadastro is null || !leitor.PodeAbrir(cadastro.Avaliacao))
        {
            return Result<CadastroAbertoDto>.Failure(AvaliacaoDaConvocacaoErrors.NaoEncontrada());
        }

        ResourceContext recurso = Recurso(query.AtoAutorizado, cadastro.Encaminhamento);
        ResultadoDoAcesso acesso = await verificador
            .ExigirAsync(PermissaoSelecao.AvaliacoesConsultar.Requisito, recurso, cancellationToken).ConfigureAwait(false);
        return acesso == ResultadoDoAcesso.Permitido
            ? await MontarAsync(leitor, cadastro, recurso, cancellationToken).ConfigureAwait(false)
            : Result<CadastroAbertoDto>.Failure(AcessoAoProcesso.RecusaOuNaoEncontrado(acesso, AvaliacaoDaConvocacaoErrors.NaoEncontrada()));
    }

    private static ResourceContext Recurso(AtoAutorizadoDaBanca ato, EncaminhamentoDaConvocacao encaminhamento) => AcessoAoProcesso.AvaliacaoDaInscricao(
        ato.Fase, encaminhamento.ProcessoSeletivoId, ato.Vinculos.EtapaId!.Value, encaminhamento.BancaId, encaminhamento.InscricaoId).Value!;

    private async Task<Result<CadastroAbertoDto>> MontarAsync(
        LeitorDosCadastros leitor, CadastroRecebido cadastro, ResourceContext recurso, CancellationToken cancellationToken)
    {
        EncaminhamentoDaConvocacao encaminhamento = cadastro.Encaminhamento;
        IReadOnlyDictionary<Guid, ConfiguracaoVigente> versoes = await ConfiguracaoDaBancaDoAto.VersoesDasChamadasAsync(
            configuracoes, encaminhamento.ProcessoSeletivoId, [encaminhamento.VersaoConfiguracaoId], cancellationToken).ConfigureAwait(false);
        ConfiguracaoVigente versao = versoes[encaminhamento.VersaoConfiguracaoId];
        if (BancaQueAnalisaCadastros.QueDistribui(versao.Configuracao, encaminhamento.BancaId) is not { } banca)
        {
            return Result<CadastroAbertoDto>.Failure(AvaliacaoDaConvocacaoErrors.NaoEncontrada());
        }

        CadastroDaBancaDto daLista = (await projecao.ProjetarAsync(leitor, [cadastro], versoes, cancellationToken).ConfigureAwait(false)).Single();
        Result<ConteudoDoCadastro> conteudo = await conteudos.LerAsync(new(versao, banca, encaminhamento, recurso), cancellationToken).ConfigureAwait(false);
        return conteudo.IsFailure
            ? Result<CadastroAbertoDto>.Failure(conteudo.Error!)
            : Result<CadastroAbertoDto>.Success(Aberto(daLista, conteudo.Value!));
    }

    private static CadastroAbertoDto Aberto(CadastroDaBancaDto daLista, ConteudoDoCadastro conteudo) =>
        new(daLista.AvaliacaoId, daLista.Modalidade, daLista.Chamada, daLista.Situacao, daLista.AtribuidaAMim, daLista.AtribuidaA)
        {
            MotivosDeDecisao = conteudo.Motivos,
            ItensDeConferencia = conteudo.ItensDeConferencia,
        };
}
