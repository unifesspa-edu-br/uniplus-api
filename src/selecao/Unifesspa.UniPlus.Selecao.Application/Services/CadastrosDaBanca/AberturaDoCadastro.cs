namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;

/// <summary>Abre um cadastro para quem o avalia ou conduz a banca, com o que a banca usa para decidir.</summary>
public sealed class AberturaDoCadastro(AcessoAoCadastro acesso, ProjecaoDosCadastros projecao, ConteudoLidoPelaBanca conteudos)
{
    internal async Task<Result<CadastroAbertoDto>> AbrirAsync(ObterCadastroDaBancaQuery query, LeitorDosCadastros leitor, CancellationToken cancellationToken)
    {
        Result<CadastroPermitido> cadastro = await acesso
            .ExigirAsync(query.AtoAutorizado, query.AvaliacaoId, leitor, cancellationToken).ConfigureAwait(false);
        return cadastro.IsFailure
            ? Result<CadastroAbertoDto>.Failure(cadastro.Error!)
            : await MontarAsync(leitor, cadastro.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<CadastroAbertoDto>> MontarAsync(
        LeitorDosCadastros leitor, CadastroPermitido cadastro, CancellationToken cancellationToken)
    {
        ConfiguracaoVigente versao = cadastro.NaVersao.Versao;
        CadastroDaBancaDto daLista = (await projecao.ProjetarAsync(leitor, [cadastro.Recebido],
            new Dictionary<Guid, ConfiguracaoVigente> { [versao.VersaoConfiguracaoId] = versao }, cancellationToken).ConfigureAwait(false)).Single();
        Result<ConteudoDoCadastro> conteudo = await conteudos
            .LerAsync(daLista.AvaliacaoId, cadastro.NaVersao, leitor, cancellationToken).ConfigureAwait(false);
        return conteudo.IsFailure
            ? Result<CadastroAbertoDto>.Failure(conteudo.Error!)
            : Result<CadastroAbertoDto>.Success(Aberto(daLista, conteudo.Value!));
    }

    private static CadastroAbertoDto Aberto(CadastroDaBancaDto daLista, ConteudoDoCadastro conteudo) =>
        new(daLista.AvaliacaoId, daLista.Modalidade, daLista.Chamada, daLista.Situacao, daLista.AtribuidaAMim, daLista.AtribuidaA)
        {
            MotivosDeDecisao = conteudo.Motivos,
            ItensDeConferencia = conteudo.ItensDeConferencia,
            Itens = conteudo.Documentos.Itens,
            EnviadoEm = conteudo.Documentos.EnviadoEm,
            DadosDeclarados = conteudo.DadosDeclarados,
            DadosCalculados = conteudo.DadosCalculados,
        };
}
