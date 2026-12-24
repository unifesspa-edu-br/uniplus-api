namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PessoasDoCalculo;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.PessoasDoCalculo;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Pagination;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Um cálculo registrado com seis pessoas, as de <see cref="ResultadosDaClassificacaoDeTeste.Concluida"/>, numa versão publicada com três
/// modalidades, em que a ordem de ocupação não é a alfabética.
/// </summary>
internal sealed class CenarioDasPessoasDoCalculo
{
    private readonly CenarioDosProdutosPrevistos _publicado = new();
    private readonly ProdutoDaFase _item = ProdutoDaFase.Criar(CenarioDosProdutosPrevistos.Materia, PapelDaPublicacaoPrevista.Preliminar);
    private readonly ItemDaClassificacao _doItem;
    internal readonly ILeitorDosCalculosDaClassificacao Calculos = Substitute.For<ILeitorDosCalculosDaClassificacao>();
    internal readonly ILeitorDasPessoasDoCurso Pessoas = Substitute.For<ILeitorDasPessoasDoCurso>();
    internal readonly IInscricaoRepository Inscricoes = Substitute.For<IInscricaoRepository>();
    internal readonly RespostaDaApiDeTeste Resposta = new();
    internal readonly Guid[] Ids;
    internal readonly CalculoDaClassificacao Calculo;

    internal CenarioDasPessoasDoCalculo(Func<Guid[], ClassificacaoCalculada>? resultado = null, int quantidade = ResultadosDaClassificacaoDeTeste.InscricoesDaConcluida)
    {
        Ids = [.. Enumerable.Range(0, quantidade).Select(static _ => Guid.CreateVersion7())];
        ClassificacaoCalculada calculada = (resultado ?? ResultadosDaClassificacaoDeTeste.Concluida)(Ids);
        Guid versao = Publicar([.. calculada.Ofertas.Select(static oferta => oferta.OfertaCursoOrigemId)]);
        _doItem = new(_item.Id, versao, new(Guid.CreateVersion7(), UnidadesDeTeste.Cga.OrigemId));
        Calculo = CalculoDaClassificacao.Registrar(OcorrenciaDoItemDoEdital.Criar(_publicado.ProcessoId, "resultado", 1), 1,
            new(versao, Guid.CreateVersion7(), new string('b', 64)), calculada, new("conta-do-ceps", "Servidora de Teste", CenarioDosProdutosPrevistos.Agora));
        Calculos.ObterSemQuantidadesAsync(_publicado.ProcessoId, Arg.Any<string>(), Calculo.Id, Arg.Any<CancellationToken>()).Returns(Calculo);
        LerDoCalculo();
        Inscricoes.ObterResumosAsync(default, default!, default!, default).ReturnsForAnyArgs(chamada =>
            [.. chamada.ArgAt<IReadOnlyList<Guid>>(1).Select(id => Resumo(Array.IndexOf(Ids, id)))]);
    }

    internal Guid Curso => Calculo.Ofertas.First().OfertaCursoOrigemId;

    private static string Numero(int pessoa) => $"UNI-0000000{pessoa}";

    internal Func<int, string> Nome { get; set; } = static pessoa => PersonasDeTeste.Candidatas[pessoa].Nome;

    /// <summary>A classificação do nome em cada versão publicada do processo, na ordem de publicação; nula na versão que não o pede.</summary>
    internal string?[] ClassesDoNome { get; init; } = ["IDENTIFICADOR"];

    /// <summary>De onde a última consulta leu as versões do processo para saber a classificação do nome.</summary>
    internal IProcessoSeletivoRepository? Versoes { get; private set; }

    internal Task<Result<PaginaDasPessoasDoCalculo>> ListarAsync(DecisoesDeAcessoDeTeste persona, FiltroDasPessoasDoCalculo? filtro = null,
        PedidoDaPaginaEmMemoria? pagina = null, Guid? calculo = null, Guid? curso = null) =>
        Consulta(persona).ListarAsync(new(_publicado.ProcessoId, _doItem, new(calculo ?? Calculo.Id, curso ?? Curso),
            filtro ?? new(null, null, false), pagina ?? new(null, null, 50, PaginationDirection.Next)), CancellationToken.None);

    internal Task<Result<DetalheDaPessoaDoCalculoDto>> ObterAsync(DecisoesDeAcessoDeTeste persona, Guid inscricao, Guid? calculo = null, Guid? curso = null) =>
        Consulta(persona).ObterAsync(new(_publicado.ProcessoId, _doItem, new(calculo ?? Calculo.Id, curso ?? Curso), inscricao), CancellationToken.None);

    private ConsultaDasPessoasDoCalculo Consulta(DecisoesDeAcessoDeTeste persona)
    {
        (IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) = VersoesDoNomeDeTeste.ProcessoComNome(_publicado.ProcessoId, ClassesDoNome);
        Versoes = processos;
        return new(new ProjetorDasPessoasDoCalculo(new ProjetorDeItens(persona.Verificador, Resposta.Decisoes), persona.Verificador,
                new AcessoAsInscricoesExibidas(persona.Verificador), processos, codecs),
            new LeituraDoCursoNoCalculo(new ConfiguracaoVigenteDoProcesso(_publicado.Processos, _publicado.Codecs), Calculos, Pessoas),
            Pessoas, Inscricoes, new PaginadorEmMemoria());
    }

    private ResumoDaInscricaoDoProcesso Resumo(int pessoa) =>
        new(Ids[pessoa], Numero(pessoa), SituacaoInscricao.Enviada, Guid.CreateVersion7(), Curso, null, Nome(pessoa), null, null);

    // Como o banco devolveria: sem ordem definida.
    private void LerDoCalculo()
    {
        Pessoas.ListarAsync(default, default, default, default, default).ReturnsForAnyArgs((IReadOnlyList<PessoaDoCurso>?)null);
        foreach (OfertaDoCalculo oferta in Calculo.Ofertas)
        {
            Pessoas.ListarAsync(_publicado.ProcessoId, Calculo.Id, oferta.OfertaCursoOrigemId, Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
                .Returns(chamada => [.. oferta.Participacoes.Where(p => chamada.ArgAt<Guid?>(3) is not { } pedida || p.InscricaoId == pedida).Select(NaLista).Reverse()]);
            Pessoas.LerNoCursoAsync(_publicado.ProcessoId, Calculo.Id, oferta.OfertaCursoOrigemId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
                .Returns(chamada => [.. oferta.Participacoes.Where(p => chamada.ArgAt<IReadOnlyCollection<Guid>>(3).Contains(p.InscricaoId)).Reverse()]);
        }
    }

    private PessoaDoCurso NaLista(ParticipacaoNoCalculo participacao) => new()
    {
        InscricaoId = participacao.InscricaoId,
        NumeroInscricao = Numero(Array.IndexOf(Ids, participacao.InscricaoId)),
        NumeroDaOpcao = participacao.NumeroDaOpcao,
        Posicao = participacao.Posicao,
        Modalidades = participacao.Modalidades,
        Eliminada = participacao.Situacao == SituacaoDaParticipacao.Eliminada,
        EmDisputaPelaUltimaVaga = participacao.EmDisputaPelaUltimaVaga,
        Vaga = participacao.Vaga is { } vaga ? new(vaga.ModalidadeDaVaga, vaga.ModalidadeUtilizada) : null,
        TemVagaEmOutroCurso = false,
        Colocacoes = [.. participacao.Colocacoes.Select(static item => new ColocacaoDaPessoaNaModalidade(item.Modalidade, item.Colocacao))],
    };

    private Guid Publicar(Guid[] cursos)
    {
        _publicado.Cronograma([CenarioDosProdutosPrevistos.Fase("RESULTADO", 1, _item)]);
        VersaoConfiguracao versao = _publicado.Processos.ObterVersaoVigenteAsync(
            _publicado.ProcessoId, CenarioDosProdutosPrevistos.Agora, CancellationToken.None).GetAwaiter().GetResult()!;
        EnvelopeReidratado lido = _publicado.Codecs.Reidratar(versao).Value!;
        _publicado.Codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(new(VersaoComTresModalidades.De(lido.Configuracao, cursos),
            lido.Dados, lido.HashDocumento, lido.FusoHorario, lido.Retificacao, lido.Conformidade, lido.DadosDeCatalogo)));
        _publicado.Processos.ObterVersaoDoProcessoAsync(_publicado.ProcessoId, versao.Id, Arg.Any<CancellationToken>()).Returns(versao);
        return versao.Id;
    }
}
