namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>
/// Abre um cadastro para quem o avalia ou conduz a banca, com o que a banca usa para decidir, o parecer que vale ou a última devolução e o que
/// impede agora quem consulta de registrar o parecer ou de devolver o cadastro.
/// </summary>
public sealed class AberturaDoCadastro(AcessoAoCadastro acesso, ProjecaoDosCadastros projecao, ConteudoLidoPelaBanca conteudos,
    LeituraDaAnaliseDoCadastro analises, LeituraDasMarcacoesSalvas marcacoes, LeituraDaPreAnalise preAnalise,
    ImpedimentosDoCadastro impedimentos)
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
            : await CompletarAsync(ato, cadastro, daLista, conteudo.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<CadastroAbertoDto>> CompletarAsync(AtoAutorizadoDaBanca ato, CadastroPermitido cadastro,
        CadastroDaBancaDto daLista, ConteudoDoCadastro conteudo, CancellationToken cancellationToken)
    {
        Result<(IReadOnlyList<ImpedimentoDoParecerDto>? DoParecer, IReadOnlyList<ImpedimentoDoAtoDto>? DaDevolucao)> lidos =
            await impedimentos.ListarAsync(ato, cadastro, conteudo, cancellationToken).ConfigureAwait(false);
        return lidos.IsFailure
            ? Result<CadastroAbertoDto>.Failure(lidos.Error!)
            : await ComAAnaliseAsync(ato, cadastro, daLista, conteudo, lidos.Value, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<CadastroAbertoDto>> ComAAnaliseAsync(AtoAutorizadoDaBanca ato, CadastroPermitido cadastro,
        CadastroDaBancaDto daLista, ConteudoDoCadastro conteudo,
        (IReadOnlyList<ImpedimentoDoParecerDto>? DoParecer, IReadOnlyList<ImpedimentoDoAtoDto>? DaDevolucao) lidos,
        CancellationToken cancellationToken)
    {
        CadastroAbertoParaLer paraLer = new(cadastro.Leitor, cadastro.Recebido.Avaliacao, cadastro.NaVersao, conteudo);
        Result<AnaliseLida> analise = await analises.LerAsync(paraLer, cancellationToken).ConfigureAwait(false);
        if (analise.IsFailure) return Result<CadastroAbertoDto>.Failure(analise.Error!);
        Result<MarcacoesSalvas?> salvas = await marcacoes.LerAsync(paraLer, cancellationToken).ConfigureAwait(false);
        if (salvas.IsFailure) return Result<CadastroAbertoDto>.Failure(salvas.Error!);

        CadastroAbertoDto aberto = await preAnalise.CompletarAsync(
            Aberto(daLista, conteudo, (analise.Value!, salvas.Value), Versao(cadastro, conteudo), lidos), conteudo,
            new(cadastro.Recebido, cadastro.NaVersao.Banca, cadastro.Leitor), salvas.Value, cancellationToken).ConfigureAwait(false);
        return Result<CadastroAbertoDto>.Success(ComAReserva(ComQuemEAPessoa(aberto, conteudo.Documentos.Lido.Identificacao,
            await PodeRevelarCpfAsync(ato, cadastro.NaVersao, cancellationToken).ConfigureAwait(false)), daLista));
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

    private static CadastroAbertoDto ComAReserva(CadastroAbertoDto aberto, CadastroDaBancaDto daLista) =>
        aberto with { Reservado = daLista.Reservado, ReservadoAMim = daLista.ReservadoAMim, ReservadoA = daLista.ReservadoA };

    private static CadastroAbertoDto Aberto(CadastroDaBancaDto daLista, ConteudoDoCadastro conteudo,
        (AnaliseLida Analise, MarcacoesSalvas? Salvas) lidas, string versao,
        (IReadOnlyList<ImpedimentoDoParecerDto>? DoParecer, IReadOnlyList<ImpedimentoDoAtoDto>? DaDevolucao) impedimentos) =>
        new(daLista.AvaliacaoId, daLista.NumeroInscricao, daLista.Nome, daLista.Modalidade, daLista.Chamada, daLista.Situacao,
            daLista.AtribuidaAMim, daLista.AtribuidaA, versao)
        {
            MotivosDeDecisao = conteudo.Motivos,
            ItensDeConferencia = Respondidos(conteudo, lidas),
            ParecerVigente = lidas.Analise.Parecer?.ParaQuemLe(conteudo),
            UltimaDevolucao = lidas.Analise.UltimaDevolucao,
            Itens = conteudo.Documentos.Itens,
            EnviadoEm = conteudo.Documentos.EnviadoEm,
            ImpedimentosDoParecer = impedimentos.DoParecer,
            ImpedimentosDaDevolucao = impedimentos.DaDevolucao,
            DadosDeclarados = conteudo.DadosDeclarados,
            DadosCalculados = conteudo.DadosCalculados,
            RespostasQueDispensaram = conteudo.Documentos.RespostasQueDispensaram,
        };

    // O rascunho é mais novo que o parecer: quando há os dois, as respostas são as dele.
    private static IReadOnlyList<ItemAConferirDto> Respondidos(ConteudoDoCadastro conteudo, (AnaliseLida Analise, MarcacoesSalvas? Salvas) lidas) =>
        lidas.Salvas?.Responder(conteudo.ItensDeConferencia, conteudo.Documentos.EnviadoEm)
            ?? lidas.Analise.Responder(conteudo.ItensDeConferencia);
}
