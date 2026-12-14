namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal sealed class FluxoDaInscricaoDeTeste
{
    public IConsultasDaInscricaoDoDono Consultas { get; init; } = Substitute.For<IConsultasDaInscricaoDoDono>();
    public IInscricaoRepository Inscricoes { get; init; } = Substitute.For<IInscricaoRepository>();
    public ICertameDivulgadoRepository Certames { get; init; } = Substitute.For<ICertameDivulgadoRepository>();
    public IProcessoSeletivoRepository Processos { get; init; } = Substitute.For<IProcessoSeletivoRepository>();
    public ICorrecaoPendenteRepository Correcoes { get; init; } = Substitute.For<ICorrecaoPendenteRepository>();
    public IDocumentoDaInscricaoRepository Documentos { get; init; } = Substitute.For<IDocumentoDaInscricaoRepository>();
    public IRegistroCodecsEnvelope Codecs { get; init; } = Substitute.For<IRegistroCodecsEnvelope>();
    public IResolvedorFusoInstitucional Fuso { get; init; } = DivulgacaoDeTeste.Fuso();
    public IConferenciaEnderecoGeo Geo { get; init; } = Substitute.For<IConferenciaEnderecoGeo>();
    public IEnderecoNoAcervoPublico Enderecos { get; init; } = DivulgacaoDeTeste.Enderecos();
    public TimeProvider Relogio { get; init; } = DivulgacaoDeTeste.Relogio;
    public IEnviosDeFormulario Envios { get; init; } = Substitute.For<IEnviosDeFormulario>();
    public IUnitOfWork UnitOfWork { get; init; } = Substitute.For<IUnitOfWork>();
    public IUserContext Usuario { get; init; } = Substitute.For<IUserContext>();

    private PeriodoDaInscricaoResolver Periodo => new(Processos, Codecs, Fuso);
    public PermissaoParaAlterarArquivosResolver Permissao => new(Processos, Codecs, Periodo, Fuso);
    private VersaoDaInscricaoResolver Versao => new(Processos, Codecs);
    public LeituraDaInscricao Leitura => new(Versao, new ContextoDaVersaoFixadaResolver(Processos, Codecs),
        new VisaoDaInscricaoDoCandidato(Correcoes, new DocumentosEnviadosDaInscricao(Documentos, Correcoes, Permissao), Envios), new PreparacaoDaAvaliacaoDaInscricao(Geo), Enderecos, new RelogioDoEnvio(Relogio, Fuso), new AlteracaoNaoEnviadaDaInscricao(new PrazoDaCorrecaoDoComprovante(Processos, Codecs, Fuso, Relogio)));

    public Task<Result<InscricaoDto>> IniciarAsync(IniciarInscricaoCommand command, CancellationToken cancellationToken) =>
        IniciarInscricaoCommandHandler.Handle(command, new InscricaoDoDono(Consultas, Usuario), Usuario,
            new InicioDaInscricao(Inscricoes, Processos, Periodo, Usuario, Relogio, Codecs), Leitura, UnitOfWork, cancellationToken);

    public Task<Result<InscricaoDto>> ObterAsync(ObterInscricaoQuery query, CancellationToken cancellationToken) =>
        ObterInscricaoQueryHandler.Handle(query, new InscricaoDoDono(Consultas, Usuario), Leitura, cancellationToken);
    public Task<Result<AvaliacaoDaInscricaoDto>> AvaliarAsync(AvaliarInscricaoQuery query, CancellationToken cancellationToken) =>
        AvaliarInscricaoQueryHandler.Handle(query, new InscricaoDoDono(Consultas, Usuario),
            new ConsultaDaAvaliacaoDaInscricao(Periodo, Versao, new ContextoDaVersaoFixadaResolver(Processos, Codecs),
                new DocumentosEnviadosDaInscricao(Documentos, Correcoes, Permissao), new PreparacaoDaAvaliacaoDaInscricao(Geo), Fuso, Enderecos), Relogio, cancellationToken);

}
