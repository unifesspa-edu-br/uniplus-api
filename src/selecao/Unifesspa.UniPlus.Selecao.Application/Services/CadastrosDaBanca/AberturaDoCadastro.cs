namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Abre um cadastro para quem o avalia ou conduz a banca, com o que a banca usa para decidir, o parecer que vale ou a última devolução e o que
/// impede agora quem consulta de registrar o parecer ou de devolver o cadastro.
/// </summary>
public sealed class AberturaDoCadastro(AcessoAoCadastro acesso, ProjecaoDosCadastros projecao, ConteudoLidoPelaBanca conteudos,
    LeituraDaAnaliseDoCadastro analises, ImpedimentosDoParecer impedimentosDoParecer,
    ImpedimentosDaDevolucao impedimentosDaDevolucao)
{
    internal async Task<Result<CadastroAbertoDto>> AbrirAsync(ObterCadastroDaBancaQuery query, LeitorDosCadastros leitor, CancellationToken cancellationToken)
    {
        Result<CadastroPermitido> cadastro = await acesso
            .ExigirAsync(query.AtoAutorizado, query.AvaliacaoId, leitor, cancellationToken).ConfigureAwait(false);
        return cadastro.IsFailure
            ? Result<CadastroAbertoDto>.Failure(cadastro.Error!)
            : await MontarAsync(query.AtoAutorizado, leitor, cadastro.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<CadastroAbertoDto>> MontarAsync(
        AtoAutorizadoDaBanca ato, LeitorDosCadastros leitor, CadastroPermitido cadastro, CancellationToken cancellationToken)
    {
        ConfiguracaoVigente versao = cadastro.NaVersao.Versao;
        CadastroDaBancaDto daLista = (await projecao.ProjetarAsync(leitor, [cadastro.Recebido],
            new Dictionary<Guid, ConfiguracaoVigente> { [versao.VersaoConfiguracaoId] = versao }, cancellationToken).ConfigureAwait(false)).Single();
        Result<ConteudoDoCadastro> conteudo = await conteudos
            .LerAsync(daLista.AvaliacaoId, cadastro.NaVersao, leitor, cancellationToken).ConfigureAwait(false);
        return conteudo.IsFailure
            ? Result<CadastroAbertoDto>.Failure(conteudo.Error!)
            : await CompletarAsync(ato, leitor, cadastro.Recebido, daLista, conteudo.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<CadastroAbertoDto>> CompletarAsync(AtoAutorizadoDaBanca ato, LeitorDosCadastros leitor, CadastroRecebido cadastro,
        CadastroDaBancaDto daLista, ConteudoDoCadastro conteudo, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<ImpedimentoDoParecerDto>> parecer = await impedimentosDoParecer
            .ListarAsync(ato, leitor, cadastro, conteudo.Documentos, cancellationToken).ConfigureAwait(false);
        Result<IReadOnlyList<ImpedimentoDaDevolucaoDto>?> devolucao = await impedimentosDaDevolucao
            .ListarAsync(ato, leitor, cadastro, cancellationToken).ConfigureAwait(false);
        if ((parecer.Error ?? devolucao.Error) is { } falha)
        {
            return Result<CadastroAbertoDto>.Failure(falha);
        }

        AnaliseLida analise = await analises.LerAsync(leitor, cadastro.Avaliacao, cancellationToken).ConfigureAwait(false);
        string versao = RevisaoDoCadastro.ETagDe(cadastro.VersaoDaAvaliacao, conteudo.Documentos.Lido.ComprovantesDaRevisao);
        CadastroAbertoDto aberto = Aberto(daLista, conteudo, analise, versao, parecer.Value!, devolucao.Value);
        return Result<CadastroAbertoDto>.Success(ComQuemEAPessoa(aberto, conteudo.Documentos.Lido.Identificacao));
    }

    private static CadastroAbertoDto ComQuemEAPessoa(CadastroAbertoDto aberto, IdentificacaoNoCadastro pessoa) =>
        aberto with { NomeCivil = pessoa.NomeCivil, NomeSocial = pessoa.NomeSocial, Cpf = pessoa.Cpf };

    private static CadastroAbertoDto Aberto(CadastroDaBancaDto daLista, ConteudoDoCadastro conteudo, AnaliseLida analise,
        string versao, IReadOnlyList<ImpedimentoDoParecerDto> doParecer, IReadOnlyList<ImpedimentoDaDevolucaoDto>? daDevolucao) =>
        new(daLista.AvaliacaoId, daLista.NumeroInscricao, daLista.Nome, daLista.Modalidade, daLista.Chamada, daLista.Situacao,
            daLista.AtribuidaAMim, daLista.AtribuidaA, versao)
        {
            MotivosDeDecisao = conteudo.Motivos,
            ItensDeConferencia = analise.Responder(conteudo.ItensDeConferencia),
            ParecerVigente = analise.Parecer?.ParaQuemLe(conteudo),
            UltimaDevolucao = analise.UltimaDevolucao,
            Itens = conteudo.Documentos.Itens,
            EnviadoEm = conteudo.Documentos.EnviadoEm,
            ImpedimentosDoParecer = doParecer,
            ImpedimentosDaDevolucao = daDevolucao,
            DadosDeclarados = conteudo.DadosDeclarados,
            DadosCalculados = conteudo.DadosCalculados,
        };
}
