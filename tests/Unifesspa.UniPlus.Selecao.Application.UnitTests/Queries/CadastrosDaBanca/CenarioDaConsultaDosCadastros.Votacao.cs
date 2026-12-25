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
internal sealed partial class CenarioDaConsultaDosCadastros
{
    private readonly List<VotoDaAvaliacao> _votos = [];
    private readonly List<VotacaoDaAvaliacao> _votacoesEncerradas = [];
    private readonly List<VotacaoDaAvaliacao> _votacoesDevolvidas = [];
    private readonly List<DesignacaoNaBanca> _integrantes = [];

    internal IVotacoesDaAvaliacaoRepository Votacoes { get; } = Substitute.For<IVotacoesDaAvaliacaoRepository>();
    internal IUnitOfWork Unidade { get; } = Substitute.For<IUnitOfWork>();
    internal IComposicaoDaBancaRepository Composicoes { get; } = Substitute.For<IComposicaoDaBancaRepository>();
    internal IComprovanteDaInscricaoRepository Comprovantes { get; } = Substitute.For<IComprovanteDaInscricaoRepository>();
    internal DesignacaoNaBanca Integrante { get; private set; } = null!;
    internal DesignacaoNaBanca Presidencia { get; private set; } = null!;
    internal DesignacaoNaBanca Vice { get; private set; } = null!;

    internal void AtuarComo(DesignacaoNaBanca designacao)
    {
        Designacao = designacao;
        _usuario.UserId.Returns(designacao.Pessoa.ContaId);
    }

    /// <summary>A banca perde um dos titulares, e deixa de poder decidir.</summary>
    internal void RetirarDaBanca(DesignacaoNaBanca designacao) => _integrantes.Remove(designacao);

    /// <summary>A configuração muda depois de o acesso ter sido decidido.</summary>
    internal void MudarAConfiguracaoDepoisDoAcesso() =>
        Ato = new(Guid.CreateVersion7(), Ato.Fase, Ato.TipoFaseOrigemId, Ato.Vinculos);

    /// <summary>Um cadastro recebido e enviado, que os atos da votação também encontram.</summary>
    internal CadastroRecebido ReceberParaVotar(Guid versaoId, bool enviado = true)
    {
        CadastroRecebido cadastro = Receber(versaoId);
        if (enviado) EnviarHabilitacao(cadastro.Encaminhamento.ConvocacaoId, "900");
        Avaliacoes.ObterNaBancaAsync(cadastro.Avaliacao.Id, Banca.Id, Arg.Any<CancellationToken>())
            .Returns(new CadastroNaBanca(cadastro.Avaliacao, versaoId, cadastro.Encaminhamento.ChamadaId));
        return cadastro;
    }

    internal PrecondicaoIfMatch VersaoLida(CadastroRecebido cadastro) =>
        PrecondicaoIfMatch.DeTags([RevisaoDoCadastro.ETagDe(VersaoDaLinha, ComprovantesDaLeitura(cadastro))]);

    internal Task<Result<VotoDaVotacaoRegistradoDto>> VotarAsync(CadastroRecebido cadastro, string? sentido = "DESFAVORAVEL",
        int numero = 1, PrecondicaoIfMatch? precondicao = null, string? observacao = "O documento está ilegível.") =>
        VotarNaAvaliacaoCommandHandler.Handle(new(Processo.ProcessoId, Ato, cadastro.Avaliacao.Id, precondicao ?? VersaoLida(cadastro),
            numero, new(sentido, observacao, [])), Voto(), CancellationToken.None);

    internal Task<Result<EncerramentoDaVotacaoDto>> EncerrarAsync(CadastroRecebido cadastro, int numero = 1) =>
        EncerrarVotacaoCommandHandler.Handle(new(Processo.ProcessoId, Ato, cadastro.Avaliacao.Id, numero),
            new(Leitura(Cadastros()), Trava(), Situacao(), Gravacao()), CancellationToken.None);

    internal Task<Result<ParecerDaVotacaoRegistradoDto>> RegistrarParecerAsync(CadastroRecebido cadastro, Guid motivoId,
        string? fundamentacao = "O documento não comprova o requisito.", int numero = 1, PrecondicaoIfMatch? precondicao = null) =>
        RegistrarParecerDaVotacaoCommandHandler.Handle(new(Processo.ProcessoId, Ato, cadastro.Avaliacao.Id,
            precondicao ?? VersaoLida(cadastro), numero, new(motivoId, fundamentacao, [])), Parecer(), CancellationToken.None);

    internal Task<Result<CadastroDevolvidoDto>> DevolverAsync(CadastroRecebido cadastro,
        string? justificativa = "O documento precisa de outra conferência.", PrecondicaoIfMatch? precondicao = null) =>
        DevolverCadastroCommandHandler.Handle(new(Processo.ProcessoId, Ato, cadastro.Avaliacao.Id,
            precondicao ?? VersaoLida(cadastro), justificativa), LeituraDaDevolucao(), new(Cifrador), Devolucao(), CancellationToken.None);

    internal Task<Result<VotacaoDaAvaliacaoDto>> ConsultarVotacaoAsync(CadastroRecebido cadastro) =>
        ObterVotacaoDaAvaliacaoQueryHandler.Handle(new(Processo.ProcessoId, Ato, cadastro.Avaliacao.Id),
            new ConsultaDaVotacao(Leitura(Cadastros()), Votacoes, Composicoes, Situacao(), Verificador, Autoria()), CancellationToken.None);

    private void PrepararAVotacao()
    {
        Integrante = Designada(Designacao!);
        Presidencia = Titular("presidencia", FuncaoNaBanca.Presidencia);
        Vice = Titular("vice", FuncaoNaBanca.VicePresidencia);
        _integrantes.AddRange([Integrante, Presidencia, Vice]);
        Composicoes.ObterDaBancaAsync(Banca.Id, Arg.Any<CancellationToken>()).Returns(_ => new ComposicaoDaBanca(Banca.Id, _integrantes, []));
        Avaliacoes.ObterVersaoDaLinha(Arg.Any<AvaliacaoDaConvocacao>()).Returns(VersaoDaLinha);
        PrepararOsVotos();
        PrepararAsDevolucoes();
        PrepararACifra();
    }

    private DesignacaoNaBanca Titular(string conta, FuncaoNaBanca funcao) => Designada(DesignacaoNaBanca.Criar(Banca.Id,
        new PessoaDaBanca(Pessoa.Emissor, conta, $"Pessoa {conta}"), TitularidadeNaBanca.Titular, funcao, Instante));

    internal DesignacaoNaBanca Suplente() => Designada(DesignacaoNaBanca.Criar(Banca.Id,
        new PessoaDaBanca(Pessoa.Emissor, "suplente", "Pessoa suplente"), TitularidadeNaBanca.Suplente, FuncaoNaBanca.Integrante, Instante));

    // Só a designação registrada em portaria tem lugar com voto.
    private static DesignacaoNaBanca Designada(DesignacaoNaBanca designacao)
    {
        designacao.Designar(Guid.CreateVersion7(), Guid.CreateVersion7(), Pessoa, Instante);
        return designacao;
    }

    private void PrepararOsVotos()
    {
        Votacoes.ObterAsync(default, default).ReturnsForAnyArgs(chamada => Coletadas(chamada.Arg<Guid>()));
        Votacoes.ListarParaContarAsync(default!, default).ReturnsForAnyArgs(chamada =>
            chamada.Arg<IReadOnlyCollection<Guid>>().ToDictionary(static id => id, Coletadas));
        Votacoes.When(repositorio => repositorio.AdicionarAsync(Arg.Any<VotoRegistrado>(), Arg.Any<CancellationToken>()))
            .Do(chamada => Guardar(chamada.Arg<VotoRegistrado>()));
        Votacoes.When(repositorio => repositorio.AdicionarAsync(Arg.Any<VotacaoDaAvaliacao>(), Arg.Any<CancellationToken>()))
            .Do(chamada => _votacoesEncerradas.Add(chamada.Arg<VotacaoDaAvaliacao>()));
    }

    // O que se devolve é sempre a decisão da última votação encerrada, com parecer ou sem ele.
    private void PrepararAsDevolucoes() =>
        Avaliacoes.When(repositorio => repositorio.AdicionarDevolucao(Arg.Any<DevolucaoDaAvaliacao>()))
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
        Cifrador.CifrarAsync(Arg.Any<VotoEmClaro>(), Arg.Any<CancellationToken>()).Returns(chamada => new VotoPreparado(
            chamada.Arg<VotoEmClaro>(), TextoSensivelCifrado.Reidratar([1]), ConteudoCifradoDasMarcacoes.Reidratar([2])));
        Cifrador.CifrarAsync(Arg.Any<ParecerEmClaro>(), Arg.Any<CancellationToken>()).Returns(chamada => new ParecerCifrado(
            chamada.Arg<ParecerEmClaro>().Conteudo.ParecerId, ConteudoCifradoDoParecer.Reidratar([1]), [],
            ConteudoCifradoDasMarcacoes.Reidratar([3])));
        Cifrador.CifrarAsync(Arg.Any<ConteudoDaDevolucao>(), Arg.Any<CancellationToken>())
            .Returns(TextoSensivelCifrado.Reidratar([4]));
    }

    private DevolucaoDoCadastro Devolucao() => new(new(Processo.Processos, Composicoes, Designacoes, Avaliacoes),
        ConferenciaDaDevolucaoDoCenario(), new(Avaliacoes, Unidade), new(Comprovantes), Autoria());

    private AutoriaDoAto Autoria() => new(_usuario, _relogio);

    private static LeituraDaAvaliacaoEmVotacao Leitura(AcessoAoCadastro cadastros) => new(cadastros);

    private SituacaoDoCadastroNaVotacao Situacao() => new(Conferencia(), new(Processo.Inscricoes), Envios);

    private ConferenciaDoEstadoParaOParecer Conferencia() => new(new(Verificador, Designacoes), new(Avaliacoes, Processo.Configuracoes),
        Avaliacoes, SituacaoDaBanca(), Inicio(),
        new(Processo.Inscricoes));

    private TravaDaAvaliacaoEmVotacao Trava() => new(new(Processo.Processos, Composicoes, Designacoes, Avaliacoes),
        new(Verificador, Designacoes), Avaliacoes, Votacoes, Composicoes, Autoria());

    private GravacaoDaVotacao Gravacao() => new(Votacoes, Unidade);

    private LeituraDosDocumentosEmVotacao Documentacao()
    {
        AcessoAoConteudoDoCadastro acesso = Conteudo();
        (LeituraDosCadastros leitura, ApuracaoDosCadastros apuracao) = Leitura();
        ConteudoLidoPelaBanca conteudos = new(Motivos, new ItensDeConferenciaDoCadastro(leitura, apuracao, acesso),
            new ItensDoCadastroAberto(new(acesso, leitura, apuracao)));
        return new(conteudos, new(Comprovantes), Avaliacoes);
    }

    private RegistroDoVoto Voto() =>
        new(Leitura(Cadastros()), Documentacao(), new(Cifrador), Trava(), Situacao(), Gravacao());

    private RegistroDoParecerDaVotacao Parecer()
    {
        PreparoDoParecerDaVotacao preparo = new(Cifrador, Avaliacoes, Votacoes);
        LeituraDosDocumentosEmVotacao documentos = Documentacao();
        return new(Leitura(Cadastros()), documentos, preparo, Trava(),
            new ConclusaoPelaVotacao(Situacao(), documentos, preparo, new(Avaliacoes, Unidade), Avaliacoes));
    }
}
