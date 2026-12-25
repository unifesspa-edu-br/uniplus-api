namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

/// <summary>O que se leu do cadastro antes dos bloqueios.</summary>
/// <param name="Avaliacao">O cadastro, lido sem o carregar para alterar, para que a leitura depois dos bloqueios venha do banco.</param>
/// <param name="DesignacaoId">A designação de quem envia o parecer.</param>
/// <param name="Itens">Os documentos que cabe à banca decidir.</param>
/// <param name="ItensSemAcesso">Os itens cujo documento quem avalia não pode abrir.</param>
/// <param name="Arquivos">Os arquivos de cada item.</param>
/// <param name="Conteudo">Os motivos e os itens de conferência da banca para o cadastro.</param>
internal sealed record CadastroLidoParaOParecer(AvaliacaoDaConvocacao Avaliacao, Guid DesignacaoId, ItensDaAnalise Itens,
    IReadOnlyCollection<Guid> ItensSemAcesso, IReadOnlyCollection<ArquivosDoItem> Arquivos, ConteudoDoCadastro Conteudo);

/// <summary>O parecer conferido e cifrado, pronto para ser gravado depois das conferências sob os bloqueios.</summary>
/// <param name="Conferido">O parecer que passou pelas conferências do conteúdo.</param>
/// <param name="Cifrado">O mesmo conteúdo, cifrado.</param>
/// <param name="UltimoParecer">O último parecer registrado para o cadastro; nulo quando não há.</param>
/// <param name="RepeteOVigente">Se o conteúdo é o mesmo do parecer que vale.</param>
internal sealed record ParecerPreparado(ParecerConferido Conferido, ParecerCifrado Cifrado, ParecerDaBanca? UltimoParecer, bool RepeteOVigente)
{
    public override string ToString() => nameof(ParecerPreparado);
}

/// <summary>
/// O que se faz antes dos bloqueios: conferir o conteúdo, cifrar e comparar com o parecer que vale. A cifra depende de outro serviço e
/// não deve prender as linhas. A recusa do conteúdo só é respondida por quem chama depois das recusas pela situação do cadastro.
/// </summary>
public sealed class PreparoDoParecer(ICifradorDoParecer cifrador, IAvaliacoesDaConvocacaoRepository avaliacoes)
{
    internal async Task<Result<ParecerPreparado>> PrepararAsync(
        ParecerInformado parecer, CadastroLidoParaOParecer lido, CancellationToken cancellationToken)
    {
        Result<ParecerConferido> conferido = ParecerConferido.Conferir(parecer, lido.Itens, lido.ItensSemAcesso,
            lido.Conteudo.MotivosDoParecer(), lido.Conteudo.ChavesDeConferencia());
        return conferido.IsFailure
            ? Result<ParecerPreparado>.ValidationFailure(conferido.Errors)
            : Result<ParecerPreparado>.Success(await CifrarAsync(conferido.Value!, lido, cancellationToken).ConfigureAwait(false));
    }

    private async Task<ParecerPreparado> CifrarAsync(ParecerConferido conferido, CadastroLidoParaOParecer lido, CancellationToken cancellationToken)
    {
        ParecerEmClaro novo = ParecerEmClaro.De(conferido, lido.Arquivos, lido.Conteudo.EscolhaDaListaId);
        ParecerDaBanca? ultimo = await avaliacoes.ObterUltimoParecerAsync(lido.Avaliacao.Id, cancellationToken).ConfigureAwait(false);
        bool repete = await RepeteAsync(novo, ultimo, lido, cancellationToken).ConfigureAwait(false);
        ParecerCifrado cifrado = await cifrador.CifrarAsync(novo, cancellationToken).ConfigureAwait(false);
        return new(conferido, cifrado, ultimo, repete);
    }

    // O parecer anterior só é decifrado para quem tem o cadastro e leu os mesmos envios: um envio novo já faz o parecer ser outro.
    // O devolvido já não vale, e registrar o mesmo conteúdo confirma a decisão.
    private async Task<bool> RepeteAsync(
        ParecerEmClaro novo, ParecerDaBanca? ultimo, CadastroLidoParaOParecer lido, CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> lidos = lido.Conteudo.Documentos.Lido.ComprovantesDaRevisao;
        bool comparavel = lido.Avaliacao.DesignacaoId == lido.DesignacaoId && lido.Avaliacao.ParecerVigenteId == ultimo?.Id;
        if (!comparavel || ultimo?.LeuOsComprovantes(lidos) != true)
        {
            return false;
        }

        ParecerVigente vigente = new(ultimo, await cifrador.DecifrarAsync(ultimo, cancellationToken).ConfigureAwait(false));
        return vigente.Repete(novo, lidos);
    }
}
