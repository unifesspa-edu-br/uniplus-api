namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static SalvarDeTeste;

/// <summary>
/// Ao salvar, o aceite sem a versão do termo e o grupo malformado são recusados juntos, e a recusa vem antes de a inscrição
/// adotar a versão divulgada: ela continua no formulário e na revisão em que estava.
/// </summary>
public sealed class RecusaDoCorpoNaoAlteraAInscricaoTests
{
    private static readonly AceiteDeTermoInput AceiteSemVersao = new(FormularioDeTeste.CodigoDaInscricao, "LGPD", null, "hash");

    private static InscricaoRequest CorpoComAceiteSemVersao() => new(null, null, null, [AceiteSemVersao]);

    private static InscricaoRequest CorpoComGrupoMalformadoEAceiteSemVersao() => new(
        null, null, new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>>(StringComparer.Ordinal) { ["DEPENDENTES"] = null! },
        [AceiteSemVersao]);

    private static (Inscricao Rascunho, VersaoConfiguracao Fixada, VersaoConfiguracao Divulgada, IProcessoSeletivoRepository Processos, IRegistroCodecsEnvelope Codecs)
        RascunhoComRetificacaoDivulgada()
    {
        FatoColetado item = FatoColetadoDeTeste.Coletando("APELIDO", 0).ComRotulo("Apelido").DeTexto("LIVRE").Construir();
        (VersaoConfiguracao fixada, ConfiguracaoPublicada configuracao) = MontarVersaoComItem(item);
        (VersaoConfiguracao divulgada, _) = MontarVersaoComItem(item);
        Inscricao rascunho = NovaInscricao(PersonasDeTeste.FernandaDrumond, "conta-1", fixada.Id);
        IProcessoSeletivoRepository processos = Substitute.For<IProcessoSeletivoRepository>();
        IRegistroCodecsEnvelope codecs = Substitute.For<IRegistroCodecsEnvelope>();
        DivulgacaoDeTeste.ConfigurarFixadaEDivulgada(
            processos, codecs, configuracao, fixada: (fixada, DivulgacaoDeTeste.FimDoPeriodo), divulgada: (divulgada, DivulgacaoDeTeste.FimDoPeriodo.AddDays(30)));

        return (rascunho, fixada, divulgada, processos, codecs);
    }

    private static IInscricaoRepository InscricoesCom(Inscricao rascunho)
    {
        IInscricaoRepository inscricoes = Substitute.For<IInscricaoRepository>();
        inscricoes.ObterAtivaPorProcessoECpfAsync(ProcessoId, rascunho.Titular.Cpf, Arg.Any<CancellationToken>()).Returns(rascunho);
        return inscricoes;
    }

    private static Task<Result<InscricaoDto>> SalvarAsync(
        Inscricao rascunho, IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs, InscricaoRequest corpo, IUnitOfWork unitOfWork)
    {
        IInscricaoRepository inscricoes = InscricoesCom(rascunho);

        return Handle(
            new SalvarInscricaoCommand(ProcessoId, corpo, PrecondicaoIfMatch.DeTags([rascunho.ETag])),
            Rascunho(inscricoes, processos, codecs, new RelogioFixo(DivulgacaoDeTeste.DentroDoPeriodo)),
            inscricoes, unitOfWork, UsuarioComCpf(rascunho.Titular.Cpf));
    }

    [Fact(DisplayName = "Salvar com o aceite sem a versão recusa o campo e deixa a inscrição no formulário e na revisão em que estava")]
    public async Task Salvar_AceiteSemVersao_RecusaSemAdotarAVersaoDivulgada()
    {
        (Inscricao rascunho, VersaoConfiguracao fixada, _, IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) = RascunhoComRetificacaoDivulgada();
        int revisao = rascunho.Revisao;
        IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();

        Result<InscricaoDto> resultado = await SalvarAsync(rascunho, processos, codecs, CorpoComAceiteSemVersao(), unitOfWork);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("aceites[0].versaoId", CodigosDeValidacao.Obrigatorio));
        rascunho.Formulario.VersaoFormularioId.Should().Be(fixada.Id);
        rascunho.Revisao.Should().Be(revisao);
        await unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Salvar com o grupo malformado e o aceite sem a versão devolve as duas recusas juntas")]
    public async Task Salvar_GrupoMalformadoEAceiteSemVersao_RecusaAsDuas()
    {
        (Inscricao rascunho, _, _, IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) = RascunhoComRetificacaoDivulgada();

        Result<InscricaoDto> resultado = await SalvarAsync(
            rascunho, processos, codecs, CorpoComGrupoMalformadoEAceiteSemVersao(), Substitute.For<IUnitOfWork>());

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("DEPENDENTES", InscricaoErrorCodes.GrupoMalFormado),
            ("aceites[0].versaoId", CodigosDeValidacao.Obrigatorio));
    }
}
