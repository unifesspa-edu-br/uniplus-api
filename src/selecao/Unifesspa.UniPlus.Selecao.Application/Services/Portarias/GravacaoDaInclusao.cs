namespace Unifesspa.UniPlus.Selecao.Application.Services.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Verificador.Contratos;

/// <summary>
/// Grava a inclusão conferida: a pessoa na portaria, o contato dela no processo e, quando veio arquivo, o envio do termo para
/// verificação, com a reconferência, na mesma transação.
/// </summary>
public sealed class GravacaoDaInclusao(
    IPortariaDeDesignacaoRepository portarias,
    IContatoDaPessoaNoProcessoRepository contatos,
    AutoriaDoAto autoria,
    IUnitOfWork unidade)
{
    internal async Task<(Result<PessoaIncluidaDto> Resposta, IEnumerable<object> Mensagens)> GravarAsync(
        InclusaoConferida inclusao, Guid analiseId, TermoEnviadoNaInclusao? enviado, CancellationToken cancellationToken)
    {
        Result<PessoaDaPortaria> pessoa = inclusao.Portaria.Incluir(new InclusaoNaPortaria(
            inclusao.Pessoa, inclusao.Termo.Id, analiseId, autoria.Autora(), autoria.Agora()));
        if (pessoa.IsFailure)
        {
            return (Result<PessoaIncluidaDto>.Failure(pessoa.Error!), []);
        }

        IEnumerable<object> mensagens = LigarTermo(inclusao, enviado);
        await GravarContatoAsync(inclusao, cancellationToken).ConfigureAwait(false);
        portarias.MarcarAlterada(inclusao.Portaria);
        await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);

        return (Result<PessoaIncluidaDto>.Success(
            new(pessoa.Value!.Id, inclusao.Pessoa.Nome!, SituacaoDoTermoNaTela.De(inclusao.Termo))), mensagens);
    }

    // O termo aproveitado já foi verificado: só o arquivo que chega agora é ligado à pessoa e vai para a verificação.
    private static IEnumerable<object> LigarTermo(InclusaoConferida inclusao, TermoEnviadoNaInclusao? enviado)
    {
        if (inclusao.TermoEnviadoEm is not { } enviadoEm)
        {
            return [];
        }

        TermoAssinadoDaBanca termo = inclusao.Termo;
        _ = termo.EnviarParaVerificacao(inclusao.Portaria.Id, inclusao.Pessoa, enviado!.ETag, enviadoEm);

        return [PedidoDeVerificacaoDoArquivoEnviado.De(termo, DestinoDoResultado.TermosDaBanca), new ConferirVerificacaoDoTermo(termo.Id)];
    }

    private async Task GravarContatoAsync(InclusaoConferida inclusao, CancellationToken cancellationToken)
    {
        await contatos.TravarAsync(inclusao.Portaria.ProcessoSeletivoId, inclusao.Pessoa, cancellationToken).ConfigureAwait(false);
        ContatoDaPessoaNoProcesso contato = ContatoDaPessoaNoProcesso.Criar(
            inclusao.Portaria.ProcessoSeletivoId, inclusao.Pessoa, inclusao.Contato);
        contato.GravarEmailInstitucional(inclusao.EmailInstitucional);
        await contatos.GravarAsync(contato, cancellationToken).ConfigureAwait(false);
    }
}
