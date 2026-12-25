namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>
/// Abre um cadastro para quem o avalia ou conduz a banca, com o que a banca usa para decidir, o parecer que vale ou a última devolução e o que
/// impede agora quem consulta de registrar o parecer ou de devolver o cadastro.
/// </summary>
public sealed class AberturaDoCadastro(AcessoAoCadastro acesso, ProjecaoDosCadastros projecao, ConteudoLidoPelaBanca conteudos,
    LeituraDaAnaliseDoCadastro analises, ImpedimentosDoParecer impedimentosDoParecer,
    ImpedimentosDaDevolucao impedimentosDaDevolucao)
{
    internal async Task<Result<CadastroAbertoDto>> AbrirAsync(ObterCadastroDaBancaQuery query, CancellationToken cancellationToken)
    {
        Result<CadastroPermitido> cadastro = await acesso
            .ExigirAsync(query.AtoAutorizado, query.ProcessoSeletivoId, query.AvaliacaoId, cancellationToken).ConfigureAwait(false);
        return cadastro.IsFailure
            ? Result<CadastroAbertoDto>.Failure(cadastro.Error!)
            : await MontarAsync(query.AtoAutorizado, cadastro.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<CadastroAbertoDto>> MontarAsync(
        AtoAutorizadoDaBanca ato, CadastroPermitido cadastro, CancellationToken cancellationToken)
    {
        LeitorDosCadastros leitor = cadastro.Leitor;
        ConfiguracaoVigente versao = cadastro.NaVersao.Versao;
        CadastroDaBancaDto daLista = (await projecao.ProjetarAsync(leitor, [cadastro.Recebido],
            new Dictionary<Guid, ConfiguracaoVigente> { [versao.VersaoConfiguracaoId] = versao }, cancellationToken).ConfigureAwait(false)).Single();
        Result<ConteudoDoCadastro> conteudo = await conteudos
            .LerAsync(daLista.AvaliacaoId, cadastro.NaVersao, leitor, cancellationToken).ConfigureAwait(false);
        return conteudo.IsFailure
            ? Result<CadastroAbertoDto>.Failure(conteudo.Error!)
            : await CompletarAsync(ato, leitor, cadastro, daLista, conteudo.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<CadastroAbertoDto>> CompletarAsync(AtoAutorizadoDaBanca ato, LeitorDosCadastros leitor, CadastroPermitido cadastro,
        CadastroDaBancaDto daLista, ConteudoDoCadastro conteudo, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<ImpedimentoDoParecerDto>?> parecer = await impedimentosDoParecer
            .ListarAsync(ato, leitor, cadastro.Recebido, conteudo, cancellationToken).ConfigureAwait(false);
        Result<IReadOnlyList<ImpedimentoDoAtoDto>?> devolucao = await impedimentosDaDevolucao
            .ListarAsync(ato, leitor, cadastro.Recebido, cancellationToken).ConfigureAwait(false);
        return (parecer.Error ?? devolucao.Error) is { } falha
            ? Result<CadastroAbertoDto>.Failure(falha)
            : await ComAAnaliseAsync(ato, cadastro, daLista, conteudo, (parecer.Value, devolucao.Value), cancellationToken)
                .ConfigureAwait(false);
    }

    private async Task<Result<CadastroAbertoDto>> ComAAnaliseAsync(AtoAutorizadoDaBanca ato, CadastroPermitido cadastro,
        CadastroDaBancaDto daLista, ConteudoDoCadastro conteudo,
        (IReadOnlyList<ImpedimentoDoParecerDto>? DoParecer, IReadOnlyList<ImpedimentoDoAtoDto>? DaDevolucao) impedimentos,
        CancellationToken cancellationToken)
    {
        Result<AnaliseLida> analise = await analises.LerAsync(
            new(cadastro.Leitor, cadastro.Recebido.Avaliacao, cadastro.NaVersao, conteudo), cancellationToken).ConfigureAwait(false);
        if (analise.IsFailure)
        {
            return Result<CadastroAbertoDto>.Failure(analise.Error!);
        }

        CadastroAbertoDto aberto = Aberto(daLista, conteudo, analise.Value!, Versao(cadastro, conteudo), impedimentos);
        return Result<CadastroAbertoDto>.Success(ComQuemEAPessoa(aberto, conteudo.Documentos.Lido.Identificacao,
            await PodeRevelarCpfAsync(ato, cadastro.NaVersao, cancellationToken).ConfigureAwait(false)));
    }

    private static string Versao(CadastroPermitido cadastro, ConteudoDoCadastro conteudo) => RevisaoDoCadastro.ETagDe(
        cadastro.Recebido.VersaoDaAvaliacao, conteudo.Documentos.Lido.ComprovantesDaRevisao, conteudo.EscolhaDaListaId);

    // A banca que recebe o CPF no cadastro não tem o que revelar.
    private async Task<bool?> PodeRevelarCpfAsync(AtoAutorizadoDaBanca ato, CadastroNaVersao cadastro, CancellationToken cancellationToken) =>
        ExigenciasDaBanca.De(cadastro.Versao.Configuracao, cadastro.Banca).MostraCpfEFamilia
            ? null
            : await acesso.PodeRevelarOCpfAsync(ato, cadastro.Encaminhamento, cancellationToken).ConfigureAwait(false);

    private static CadastroAbertoDto ComQuemEAPessoa(CadastroAbertoDto aberto, IdentificacaoNoCadastro pessoa, bool? podeRevelarCpf) =>
        aberto with { NomeCivil = pessoa.NomeCivil, NomeSocial = pessoa.NomeSocial, Cpf = pessoa.Cpf, PodeRevelarCpf = podeRevelarCpf };

    private static CadastroAbertoDto Aberto(CadastroDaBancaDto daLista, ConteudoDoCadastro conteudo, AnaliseLida analise,
        string versao,
        (IReadOnlyList<ImpedimentoDoParecerDto>? DoParecer, IReadOnlyList<ImpedimentoDoAtoDto>? DaDevolucao) impedimentos) =>
        new(daLista.AvaliacaoId, daLista.NumeroInscricao, daLista.Nome, daLista.Modalidade, daLista.Chamada, daLista.Situacao,
            daLista.AtribuidaAMim, daLista.AtribuidaA, versao)
        {
            MotivosDeDecisao = conteudo.Motivos,
            ItensDeConferencia = analise.Responder(conteudo.ItensDeConferencia),
            ParecerVigente = analise.Parecer?.ParaQuemLe(conteudo),
            UltimaDevolucao = analise.UltimaDevolucao,
            Itens = conteudo.Documentos.Itens,
            EnviadoEm = conteudo.Documentos.EnviadoEm,
            ImpedimentosDoParecer = impedimentos.DoParecer,
            ImpedimentosDaDevolucao = impedimentos.DaDevolucao,
            DadosDeclarados = conteudo.DadosDeclarados,
            DadosCalculados = conteudo.DadosCalculados,
            RespostasQueDispensaram = conteudo.Documentos.RespostasQueDispensaram,
        };
}
