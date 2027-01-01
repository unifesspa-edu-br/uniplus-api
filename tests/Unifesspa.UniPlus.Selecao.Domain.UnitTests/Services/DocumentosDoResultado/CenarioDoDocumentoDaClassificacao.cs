namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services.DocumentosDoResultado;

using System.Text.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.PessoasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

/// <summary>
/// Um processo fictício sem banco, com uma versão publicada que divulga o nome completo. O último cálculo do item começa concluído,
/// atualizado, com todos os pareceres e sem erro apontado, e as duas pessoas da lista da fase podem assinar.
/// </summary>
internal sealed class CenarioDoDocumentoDaClassificacao
{
    internal const string Conta = "conta-ficticia-do-pedido";

    private static readonly Guid Processo = ApoioDoCalculoDaClassificacao.Processo;
    private static readonly DateTimeOffset Instante = CenarioDoCalculoNaPublicacao.Encerradas;
    private static readonly MotivoDeDecisao Favoravel = Motivo("PARECER_FAVORAVEL", "Condições fictícias atendidas", SentidoDoMotivo.Favoravel);
    private static readonly MotivoDeDecisao Desfavoravel = Motivo(
        "PARECER_DESFAVORAVEL", "Condição fictícia do edital não atendida", SentidoDoMotivo.Desfavoravel);

    private readonly IPublicacoesDoCalculoRepository _publicacoes = Substitute.For<IPublicacoesDoCalculoRepository>();
    private readonly IAtoDoProcessoRepository _atos = Substitute.For<IAtoDoProcessoRepository>();
    private readonly IMotivoDeDecisaoDoProcessoRepository _motivos = Substitute.For<IMotivoDeDecisaoDoProcessoRepository>();
    private readonly IInscricaoRepository _inscricoes = Substitute.For<IInscricaoRepository>();

    internal CenarioDoCalculoNaPublicacao Publicacao { get; } = new()
    {
        NomeDoProcesso = "Processo Seletivo Fictício 2027",
        Identificador = IdentificadorLegivel.Criar("ps-ficticio-2027").Value!,
        Divulgacao = ConfiguracaoDivulgacao.Criar(
            [ConfiguracaoDivulgacao.NumeroInscricao, ConfiguracaoDivulgacao.Nome], "Justificativa fictícia").Value!,
    };

    internal VersaoConfiguracao Versao { get; } = NovaVersao(9501);
    internal CalculoDaClassificacao Calculo { get; private set; } = null!;
    internal ILeitorDoCalculoDasInscricoes CalculosDasInscricoes { get; } = Substitute.For<ILeitorDoCalculoDasInscricoes>();
    internal ILeitorDoCalculoInteiro Calculos { get; } = Substitute.For<ILeitorDoCalculoInteiro>();
    internal INomesDasInscricoes Nomes { get; } = Substitute.For<INomesDasInscricoes>();
    internal IDocumentosDoResultadoRepository Documentos { get; } = Substitute.For<IDocumentosDoResultadoRepository>();
    internal CadastroDeAssinantesDeTeste Assinantes { get; } = new();

    internal IProcessoSeletivoRepository Processos => Publicacao.Processos;
    internal IPareceresDaClassificacaoRepository Pareceres => Publicacao.Pareceres;
    internal OcorrenciaDoItemDoEdital Item => Publicacao.Item;
    internal Guid FaseId => Publicacao.Fase.Id;

    internal CenarioDoDocumentoDaClassificacao(PapelDaPublicacaoPrevista papel = PapelDaPublicacaoPrevista.Preliminar)
    {
        Publicacao.ComFase(papel, CenarioDoCalculoNaPublicacao.Banca("banca_um"));
        Publicacao.Fase.DefinirAssinantes(CadastroDeAssinantesDeTeste.Lista);
        ComVersao();
        _atos.ListarDoProcessoAsync(Processo, Arg.Any<CancellationToken>()).Returns([]);
        LugarDaDecisao lugar = LugarDaDecisao.DoItemDoEdital(Item.ItemDoEdital)!;
        _motivos.ListarDaVersaoPublicadaAsync(Processo, Versao.NumeroVersao, Arg.Any<CancellationToken>()).Returns(
            [MotivoDeDecisaoDoProcesso.Copiar(Processo, lugar, Favoravel, 1, null), MotivoDeDecisaoDoProcesso.Copiar(Processo, lugar, Desfavoravel, 1, null)]);
        Calculando(DocumentoDeTeste.Vagas(1, new("AC", 1), new("LI_EP", 1)), Pessoas());
    }

    private static PessoaNoCalculo[] Pessoas() =>
    [
        Pessoa(Leandro, ComNota(800m)).Escolhendo(DocumentoDeTeste.CursoA),
        Pessoa(Fernanda, ComNota(700m)).Concorrendo("AC LI_EP").Escolhendo(DocumentoDeTeste.CursoA),
        Pessoa(Helena, FaltandoARedacao()).Escolhendo(DocumentoDeTeste.CursoA),
    ];

    /// <summary>Registra o cálculo das pessoas como o último do item, com o parecer, o número e o nome de cada uma.</summary>
    internal void Calculando(VagasDeclaradas vagas, params PessoaNoCalculo[] pessoas) =>
        ComUltimo(CalculoDaClassificacao.Registrar(Item, 1,
            new(Versao.Id, ApoioDoCalculoDaClassificacao.Etapa, ApoioDoCalculoDaClassificacao.ResumoDeTeste),
            DocumentoDeTeste.Calcular(vagas, pessoas), new("conta-ficticia", "Servidora de Teste", Instante)));

    /// <summary>Torna o cálculo o último do item, feito na versão publicada com os mesmos dados de agora.</summary>
    internal void ComUltimo(CalculoDaClassificacao calculo)
    {
        Calculo = calculo;
        Publicacao.ComUltimo(calculo);
        Publicacao.ComUltimo(Publicacao.Ultimo with { VersaoConfiguracaoId = Versao.Id, ResumoDasEntradas = ResumoDasEntradas.De(Versao.Id, []) });
        Calculos.LerAsync(Processo, calculo.Id, Arg.Any<CancellationToken>()).Returns(calculo);
        _inscricoes.ObterResumosAsync(Processo, Arg.Any<IReadOnlyList<Guid>>(), new(false, false), Arg.Any<CancellationToken>())
            .Returns(static chamada => chamada.ArgAt<IReadOnlyList<Guid>>(1).Select(Resumo).ToArray());
        Nomes.LerGravadosAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(static chamada =>
            chamada.ArgAt<IReadOnlyCollection<Guid>>(0).Select(static id => new NomeGravado(
                id, ConjuntoBasicoDaInscricao.Nome, JsonSerializer.Serialize("Pessoa Fictícia"), false)).ToArray());
        ComPareceres();
    }

    private void ComPareceres()
    {
        Dictionary<Guid, ParecerVigenteDaClassificacao> vigentes = Calculo.Inscricoes.ToDictionary(
            static inscricao => inscricao.InscricaoId, inscricao => new ParecerVigenteDaClassificacao(Parecer(inscricao.InscricaoId), inscricao));
        Pareceres.ObterVigentesAsync(Item, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(chamada =>
            chamada.ArgAt<IReadOnlyCollection<Guid>>(1).ToDictionary(static id => id, id => vigentes[id]));
    }

    internal void SemPareceres() => Publicacao.ComParecerSobre([]);

    /// <summary>A fase deixa de ter lista de assinantes.</summary>
    internal void SemListaDeAssinantes() => Publicacao.Fase.DefinirAssinantes(null);

    /// <param name="comCalculo">Se o ato publicado está ligado ao cálculo atual.</param>
    internal void ComResultadoPublicado(bool comCalculo = true)
    {
        AtoDoProcesso ato = AtoDoProcesso.Registrar(new NovoAtoDoProcesso(
            Guid.CreateVersion7(), Processo, "RESULTADO_CLASSIFICACAO", "Resultado da classificação", "1/2027", new DateOnly(2027, 1, 20),
            "Diretora Fictícia", "ceps", "ps-ficticio-2027", Guid.CreateVersion7(), [],
            PublicacaoDoItem: PublicacaoDoItemDoEdital.Original(IdentidadeDoItemDoEdital.DaChaveGravada(Item.ItemDoEdital), 1, null)), Instante).Value!;
        using (ContextoDosAtos contexto = new())
            contexto.Entry(ato).Property(static registrado => registrado.OrdemDeRegistro).CurrentValue = 1;
        _atos.ListarDoProcessoAsync(Processo, Arg.Any<CancellationToken>()).Returns([ato]);
        _publicacoes.ObterDoAtoAsync(ato.Id, Arg.Any<CancellationToken>()).Returns(
            comCalculo ? PublicacaoDoCalculo.Registrar(ato, Calculo.Id, Item) : null);
    }

    internal ConfiguracaoVigenteDoProcesso Configuracoes() => new(Processos, Publicacao.Codecs);

    internal LeituraDosDadosDoDocumento Leitura() => new(Calculos, Configuracoes(), Pareceres, new(_motivos), _inscricoes, Nomes,
        new(new(Ciclos()), _publicacoes, CalculosDasInscricoes, Configuracoes(), Pareceres, new(_motivos)));

    internal ConferenciaDoPedidoDoDocumento Conferencia() =>
        new(Configuracoes(), Publicados(), DoCalculo(), Publicacao.Ultimos, Leitura(), Assinantes.Conferencia());

    internal ConferenciaDoCalculoDoDocumento DoCalculo() => new(Ocorrencias(), Publicacao.DoUltimoCalculo(), Leitura());

    internal LeituraDaOcorrenciaDoItem Ocorrencias() => new(Ciclos());

    internal LeituraDoResultadoPublicado Publicados() => new(Ciclos(), _publicacoes);

    private LeituraDosCiclosDosItens Ciclos() => new(_atos, new(Processos, Publicacao.Codecs));

    internal PedirDocumentoDoResultadoCommand Pedido(Guid? versaoAutorizada = null) => new(Processo, new(
        Publicacao.ProdutoId, versaoAutorizada ?? Versao.Id, new(FaseId, UnidadesDeTeste.Ceps.OrigemId)));

    internal Task<Result<PedidoConferido>> ConferirAsync(Guid? versaoAutorizada = null) =>
        ((IConferenciaDoPedido<PedirDocumentoDoResultadoCommand>)Conferencia())
            .ConferirAsync(Pedido(versaoAutorizada), Instante, CancellationToken.None);

    internal async Task<PedidoConferido> ConferidoAsync() => (await ConferirAsync()).Value
        ?? throw new InvalidOperationException("O teste espera um pedido sem recusa.");

    internal OrigemDoCalculoDaClassificacao Origem()
    {
        IResolvedorFusoInstitucional fuso = Substitute.For<IResolvedorFusoInstitucional>();
        fuso.Resolver().Returns(Result<TimeZoneInfo>.Success(TimeZoneInfo.FindSystemTimeZoneById("America/Belem")));
        return new(Processos, Conferencia(), Leitura(), Publicacao.Ultimos, fuso, NullLogger<OrigemDoCalculoDaClassificacao>.Instance);
    }

    internal async Task<(Result<Guid> Resposta, object[] Mensagens)> PedirAsync()
    {
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.UserId.Returns(Conta);
        usuario.NomeCompleto.Returns("Servidora Fictícia do Pedido");
        FakeTimeProvider relogio = new(Instante);
        OrigemDoCalculoDaClassificacao origem = Origem();
        RegistroDoPedidoDoDocumento registro = new(new OrigensDoDocumento(origem, origem), Documentos, Substitute.For<IUnitOfWork>(), relogio,
            Options.Create(new GeracaoDoDocumentoDoResultadoOptions()));
        (Result<Guid> resposta, IEnumerable<object> mensagens) = await PedirDocumentoDoResultadoCommandHandler.Handle(
            Pedido(), Conferencia(), registro, usuario, relogio, CancellationToken.None);
        return (resposta, [.. mensagens]);
    }

    private void ComVersao()
    {
        Processos.ObterVersaoVigenteAsync(Processo, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(Versao);
        Processos.ObterVersaoDoProcessoAsync(Processo, Versao.Id, Arg.Any<CancellationToken>()).Returns(Versao);
        Publicacao.Codecs.LeAVersao(Versao.SchemaVersion).Returns(true);
        Publicacao.Codecs.Reidratar(Versao).Returns(_ => Result<EnvelopeReidratado>.Success(new(Publicacao.Configuracao(),
            CenarioDoCalculoNaPublicacao.Edital, new string('a', 64), "America/Belem", null, null,
            new(TiposDeAtoCongelados: new Dictionary<string, TipoDeAtoCongelado>
            {
                ["RESULTADO_CLASSIFICACAO"] = new("RESULTADO_CLASSIFICACAO", "Resultado da classificação", false, true, false),
            }))));
    }

    private ParecerDaClassificacao Parecer(Guid inscricao)
    {
        SituacaoDaPessoaNoCalculo pessoa = SituacaoDaPessoaNoCalculo.DasPessoas(Calculo, [inscricao]).Single();
        bool favoravel = pessoa.Sentido == SentidoDoMotivo.Favoravel;
        ConteudoDoParecerDaClassificacao conteudo = new((favoravel ? Favoravel : Desfavoravel).Id,
            ItensDoEditalDescumpridos.Criar(favoravel ? null : ["Item 5.2", "Item 5.1"], "itensDescumpridos").Value!, null);
        return ParecerDaClassificacao.Registrar(Calculo, pessoa, Identidade(9504), conteudo, new("conta-ficticia", "Avaliadora de Teste", Instante), null);
    }

    private static MotivoDeDecisao Motivo(string codigo, string descricao, SentidoDoMotivo sentido) =>
        MotivoDeDecisao.Criar(new(TipoMotivoDeDecisao.Classificacao.Codigo(), codigo, descricao, null, sentido)).Value!;

    private static VersaoConfiguracao NovaVersao(int ato) => VersaoConfiguracao.Abrir(
        Processo, new DocumentoCongelado([1], "0.0.10", "canonical-json/sha256@v1", new string('a', 64)), Identidade(ato), "conta-ficticia", Instante);

    private static ResumoDaInscricaoDoProcesso Resumo(Guid inscricao) =>
        new(inscricao, $"{Numero(inscricao):D8}", SituacaoInscricao.Enviada, Identidade(9505), null, null, null, null, null);

    private sealed class ContextoDosAtos : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) => optionsBuilder.UseNpgsql("Host=localhost;Database=teste");

        protected override void OnModelCreating(ModelBuilder modelBuilder) =>
            modelBuilder.Entity<AtoDoProcesso>().Ignore(a => a.Anexos).Ignore(a => a.PublicacaoComContexto).Ignore(a => a.PreliminaresDoDefinitivo);
    }
}
