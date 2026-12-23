namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.Queries.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

/// <summary>
/// Os atos da banca que decide por votação sobre os mesmos cadastros, envios e permissões da consulta. Quem pratica é a pessoa do
/// cenário, como integrante; a presidência e a vice-presidência são de outras pessoas, até o teste passar a atuar como uma delas.
/// </summary>
internal sealed class AtosDaVotacaoDeTeste
{
    private readonly CenarioDaConsultaDosCadastros _consulta;
    private readonly List<VotoDaAvaliacao> _votos = [];
    private readonly List<VotacaoDaAvaliacao> _votacoesEncerradas = [];
    private readonly List<VotacaoDaAvaliacao> _votacoesDevolvidas = [];
    private readonly List<DesignacaoNaBanca> _integrantes = [];

    internal AtosDaVotacaoDeTeste(CenarioDaConsultaDosCadastros consulta)
    {
        _consulta = consulta;
        Integrante = Designada(consulta.Designacao!);
        Presidencia = Titular("presidencia", FuncaoNaBanca.Presidencia);
        Vice = Titular("vice", FuncaoNaBanca.VicePresidencia);
        _integrantes.AddRange([Integrante, Presidencia, Vice]);
        Composicoes.ObterDaBancaAsync(Banca.Id, Arg.Any<CancellationToken>()).Returns(_ => new ComposicaoDaBanca(Banca.Id, _integrantes, []));
        consulta.Avaliacoes.ObterVersaoDaLinha(Arg.Any<AvaliacaoDaConvocacao>()).Returns(CenarioDaConsultaDosCadastros.VersaoDaLinha);
        PrepararOsVotos();
        PrepararAsDevolucoes();
        PrepararACifra();
    }

    internal IUnitOfWork Unidade { get; } = Substitute.For<IUnitOfWork>();
    internal IComposicaoDaBancaRepository Composicoes { get; } = Substitute.For<IComposicaoDaBancaRepository>();
    internal DesignacaoNaBanca Integrante { get; }
    internal DesignacaoNaBanca Presidencia { get; }
    internal DesignacaoNaBanca Vice { get; }

    private BancaDaEtapa Banca => _consulta.Banca;

    /// <summary>A banca perde um dos titulares, e deixa de poder decidir.</summary>
    internal void RetirarDaBanca(DesignacaoNaBanca designacao) => _integrantes.Remove(designacao);

    /// <summary>Um cadastro recebido e enviado, que os atos da votação também encontram.</summary>
    internal CadastroRecebido ReceberParaVotar(Guid versaoId, bool enviado = true)
    {
        CadastroRecebido cadastro = _consulta.Receber(versaoId);
        if (enviado) _consulta.EnviarHabilitacao(cadastro.Encaminhamento.ConvocacaoId, "900");
        _consulta.Avaliacoes.ObterNaBancaAsync(cadastro.Avaliacao.Id, Banca.Id, Arg.Any<CancellationToken>())
            .Returns(new CadastroNaBanca(cadastro.Avaliacao, versaoId, cadastro.Encaminhamento.ChamadaId,
                cadastro.Encaminhamento.ConvocacaoId, cadastro.Encaminhamento.InscricaoId));
        return cadastro;
    }

    internal PrecondicaoIfMatch VersaoLida(CadastroRecebido cadastro) => PrecondicaoIfMatch.DeTags(
        [RevisaoDoCadastro.ETagDe(CenarioDaConsultaDosCadastros.VersaoDaLinha, _consulta.ComprovantesDaLeitura(cadastro),
            _consulta.Escolhas.Escolhas.LastOrDefault()?.Id)]);

    internal Task<Result<VotoDaVotacaoRegistradoDto>> VotarAsync(CadastroRecebido cadastro, string? sentido = "DESFAVORAVEL",
        int numero = 1, PrecondicaoIfMatch? precondicao = null, string? observacao = "O documento está ilegível.",
        IReadOnlyList<MarcacaoInformada>? marcacoes = null) =>
        VotarNaAvaliacaoCommandHandler.Handle(new(_consulta.Processo.ProcessoId, _consulta.Ato, cadastro.Avaliacao.Id,
            precondicao ?? VersaoLida(cadastro), numero, new(sentido, observacao, marcacoes ?? [])), Voto(), CancellationToken.None);

    internal Task<Result<EncerramentoDaVotacaoDto>> EncerrarAsync(CadastroRecebido cadastro, int numero = 1) =>
        EncerrarVotacaoCommandHandler.Handle(new(_consulta.Processo.ProcessoId, _consulta.Ato, cadastro.Avaliacao.Id, numero),
            new(Leitura(), Trava(), Situacao(), Gravacao()), CancellationToken.None);

    internal Task<Result<ParecerDaVotacaoRegistradoDto>> RegistrarParecerAsync(CadastroRecebido cadastro, Guid motivoId,
        string? fundamentacao = "O documento não comprova o requisito.", int numero = 1, PrecondicaoIfMatch? precondicao = null) =>
        RegistrarParecerDaVotacaoCommandHandler.Handle(new(_consulta.Processo.ProcessoId, _consulta.Ato, cadastro.Avaliacao.Id,
            precondicao ?? VersaoLida(cadastro), numero, new(motivoId, fundamentacao, [])), Parecer(), CancellationToken.None);

    internal Task<Result<CadastroDevolvidoDto>> DevolverAsync(CadastroRecebido cadastro,
        string? justificativa = "O documento precisa de outra conferência.", PrecondicaoIfMatch? precondicao = null) =>
        DevolverCadastroCommandHandler.Handle(new(_consulta.Processo.ProcessoId, _consulta.Ato, cadastro.Avaliacao.Id,
            precondicao ?? VersaoLida(cadastro), justificativa), _consulta.LeituraDaDevolucao(), new(_consulta.Cifrador), Devolucao(),
            CancellationToken.None);

    internal Task<Result<VotacaoDaAvaliacaoDto>> ConsultarVotacaoAsync(CadastroRecebido cadastro) =>
        ObterVotacaoDaAvaliacaoQueryHandler.Handle(new(_consulta.Processo.ProcessoId, _consulta.Ato, cadastro.Avaliacao.Id),
            new ConsultaDaVotacao(Leitura(), _consulta.Votacoes, Composicoes, Situacao(), _consulta.Verificador, _consulta.Autoria(),
                _consulta.ItensDeConferencia()),
            CancellationToken.None);

    internal DesignacaoNaBanca Suplente() => Designada(DesignacaoNaBanca.Criar(Banca.Id, new PessoaDaBanca(
        CenarioDaConsultaDosCadastros.Pessoa.Emissor, "suplente", "Pessoa suplente"),
        TitularidadeNaBanca.Suplente, FuncaoNaBanca.Integrante, CenarioDaConsultaDosCadastros.Instante));

    private DesignacaoNaBanca Titular(string conta, FuncaoNaBanca funcao) => Designada(DesignacaoNaBanca.Criar(Banca.Id,
        new PessoaDaBanca(CenarioDaConsultaDosCadastros.Pessoa.Emissor, conta, $"Pessoa {conta}"),
        TitularidadeNaBanca.Titular, funcao, CenarioDaConsultaDosCadastros.Instante));

    // Só a designação registrada em portaria tem lugar com voto.
    private static DesignacaoNaBanca Designada(DesignacaoNaBanca designacao)
    {
        designacao.Designar(Guid.CreateVersion7(), Guid.CreateVersion7(), CenarioDaConsultaDosCadastros.Pessoa,
            CenarioDaConsultaDosCadastros.Instante);
        return designacao;
    }

    private void PrepararOsVotos()
    {
        IVotacoesDaAvaliacaoRepository votacoes = _consulta.Votacoes;
        votacoes.ObterAsync(default, default).ReturnsForAnyArgs(chamada => Coletadas(chamada.Arg<Guid>()));
        votacoes.ListarParaContarAsync(default!, default).ReturnsForAnyArgs(chamada =>
            chamada.Arg<IReadOnlyCollection<Guid>>().ToDictionary(static id => id, Coletadas));
        votacoes.When(repositorio => repositorio.AdicionarAsync(Arg.Any<VotoRegistrado>(), Arg.Any<CancellationToken>()))
            .Do(chamada => Guardar(chamada.Arg<VotoRegistrado>()));
        votacoes.When(repositorio => repositorio.AdicionarAsync(Arg.Any<VotacaoDaAvaliacao>(), Arg.Any<CancellationToken>()))
            .Do(chamada => _votacoesEncerradas.Add(chamada.Arg<VotacaoDaAvaliacao>()));
    }

    // O que se devolve é sempre a decisão da última votação encerrada, com parecer ou sem ele.
    private void PrepararAsDevolucoes() =>
        _consulta.Avaliacoes.When(repositorio => repositorio.AdicionarDevolucao(Arg.Any<DevolucaoDaAvaliacao>()))
            .Do(chamada => _votacoesDevolvidas.Add(_votacoesEncerradas.Last(
                votacao => votacao.AvaliacaoId == chamada.Arg<DevolucaoDaAvaliacao>().AvaliacaoId)));

    private VotacoesDaAvaliacao Coletadas(Guid avaliacaoId) => new(avaliacaoId,
        _votos.Where(voto => voto.AvaliacaoId == avaliacaoId), _votacoesEncerradas.Where(votacao => votacao.AvaliacaoId == avaliacaoId),
        _votacoesDevolvidas.Where(votacao => votacao.AvaliacaoId == avaliacaoId).Select(static votacao => votacao.Id));

    private void Guardar(VotoRegistrado registrado)
    {
        _votos.AddRange(registrado.Registros);
        if (registrado.Encerrada is { } encerrada) _votacoesEncerradas.Add(encerrada);
    }

    private void PrepararACifra()
    {
        ICifradorDoParecer cifrador = _consulta.Cifrador;
        cifrador.CifrarAsync(Arg.Any<VotoEmClaro>(), Arg.Any<CancellationToken>()).Returns(chamada => new VotoPreparado(
            chamada.Arg<VotoEmClaro>(), TextoSensivelCifrado.Reidratar([1]), ConteudoCifradoDasMarcacoes.Reidratar([2])));
        cifrador.CifrarAsync(Arg.Any<ParecerEmClaro>(), Arg.Any<CancellationToken>()).Returns(chamada => new ParecerCifrado(
            chamada.Arg<ParecerEmClaro>().Conteudo.ParecerId, ConteudoCifradoDoParecer.Reidratar([1]), [],
            ConteudoCifradoDasMarcacoes.Reidratar([3])));
        cifrador.CifrarAsync(Arg.Any<ConteudoDaDevolucao>(), Arg.Any<CancellationToken>())
            .Returns(TextoSensivelCifrado.Reidratar([4]));
    }

    private DevolucaoDoCadastro Devolucao() => new(
        new(_consulta.Processo.Processos, Composicoes, _consulta.Designacoes, _consulta.Avaliacoes),
        _consulta.ConferenciaDaDevolucaoDoCenario(), new(_consulta.Avaliacoes, Unidade), new(_consulta.Comprovantes), _consulta.Autoria());

    private LeituraDaAvaliacaoEmVotacao Leitura() => new(_consulta.Cadastros());

    private SituacaoDoCadastroNaVotacao Situacao() =>
        new(_consulta.Conferencia(), new(_consulta.Processo.Inscricoes), _consulta.Envios);

    private TravaDaAvaliacaoEmVotacao Trava() => new(
        new(_consulta.Processo.Processos, Composicoes, _consulta.Designacoes, _consulta.Avaliacoes),
        new(_consulta.Verificador, _consulta.Designacoes), _consulta.Avaliacoes, _consulta.Votacoes, Composicoes, _consulta.Autoria());

    private GravacaoDaVotacao Gravacao() => new(_consulta.Votacoes, Unidade);

    private LeituraDosDocumentosEmVotacao Documentacao()
    {
        AcessoAoConteudoDoCadastro acesso = _consulta.Conteudo();
        (LeituraDosCadastros leitura, ApuracaoDosCadastros apuracao) = _consulta.LeituraDosEnvios();
        ConteudoLidoPelaBanca conteudos = new(_consulta.Motivos, new ItensDeConferenciaDoCadastro(leitura, apuracao, acesso, _consulta.Escolhas),
            new ItensDoCadastroAberto(new(acesso, leitura, apuracao)));
        return new(conteudos, new(_consulta.Comprovantes), _consulta.Avaliacoes);
    }

    private RegistroDoVoto Voto() =>
        new(Leitura(), Documentacao(), new(_consulta.Cifrador), Trava(), Situacao(), Gravacao());

    private RegistroDoParecerDaVotacao Parecer()
    {
        PreparoDoParecerDaVotacao preparo = new(_consulta.Cifrador, _consulta.Avaliacoes, _consulta.Votacoes);
        LeituraDosDocumentosEmVotacao documentos = Documentacao();
        return new(Leitura(), documentos, preparo, Trava(),
            new ConclusaoPelaVotacao(Situacao(), documentos, preparo, new(_consulta.Avaliacoes, _consulta.Rascunhos, Unidade), _consulta.Avaliacoes));
    }
}
