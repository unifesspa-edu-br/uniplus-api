namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static FormularioDoEnvioDeTeste;
using static SubmeterDeTeste;

/// <summary>
/// Ao enviar, o aceite sem a versão do termo e o grupo malformado são recusados juntos, e a recusa vem antes de a inscrição
/// adotar a versão divulgada: ela continua no formulário e na revisão em que estava.
/// </summary>
public sealed class RecusaDoCorpoNaoAlteraAInscricaoNoEnvioTests
{
    private static readonly AceiteDeTermoInput AceiteSemVersao = new(FormularioDeTeste.CodigoDaInscricao, "LGPD", null, "hash");

    private static InscricaoRequest CorpoComAceiteSemVersao() => new(null, null, null, [AceiteSemVersao]);

    private static InscricaoRequest CorpoComGrupoMalformadoEAceiteSemVersao() => new(
        null, null, new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>>(StringComparer.Ordinal) { ["DEPENDENTES"] = null! },
        [AceiteSemVersao]);

    private static (Inscricao Rascunho, VersaoConfiguracao Fixada, IProcessoSeletivoRepository Processos, IRegistroCodecsEnvelope Codecs)
        RascunhoComRetificacaoDivulgada()
    {
        (VersaoConfiguracao fixada, ConfiguracaoPublicada configuracao, _) = MontarVersaoComItemObrigatorioETermo();
        (VersaoConfiguracao divulgada, _, _) = MontarVersaoComItemObrigatorioETermo();
        Inscricao rascunho = NovaInscricao(PersonasDeTeste.FernandaDrumond, "conta-1", fixada.Id);
        IProcessoSeletivoRepository processos = Substitute.For<IProcessoSeletivoRepository>();
        IRegistroCodecsEnvelope codecs = Substitute.For<IRegistroCodecsEnvelope>();
        DivulgacaoDeTeste.ConfigurarFixadaEDivulgada(
            processos, codecs, configuracao, fixada: (fixada, DivulgacaoDeTeste.FimDoPeriodo), divulgada: (divulgada, DivulgacaoDeTeste.FimDoPeriodo.AddDays(30)));

        return (rascunho, fixada, processos, codecs);
    }

    private static Task<Result<ReciboDaInscricaoDto>> EnviarAsync(
        Inscricao rascunho, IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs, InscricaoRequest corpo, IUnitOfWork unitOfWork)
    {
        IConsultasDaInscricaoDoDono consultas = Substitute.For<IConsultasDaInscricaoDoDono>();
        consultas.ConfigurarLeituraDoDono(rascunho);
        return new SubmissaoDeTeste(Substitute.For<IInscricaoRepository>(), processos, codecs, unitOfWork, UsuarioComCpf(rascunho.Titular.Cpf))
        {
            Consultas = consultas,
            Relogio = new RelogioFixo(DivulgacaoDeTeste.DentroDoPeriodo),
        }.SubmeterAsync(new SubmeterInscricaoCommand(ProcessoId, corpo, PrecondicaoIfMatch.DeTags([rascunho.ETag])));
    }

    [Fact(DisplayName = "Enviar com o aceite sem a versão recusa o campo e deixa a inscrição no formulário e na revisão em que estava")]
    public async Task Submeter_AceiteSemVersao_RecusaSemAdotarAVersaoAtual()
    {
        (Inscricao rascunho, VersaoConfiguracao fixada, IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) = RascunhoComRetificacaoDivulgada();
        int revisao = rascunho.Revisao;
        IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();

        Result<ReciboDaInscricaoDto> resultado = await EnviarAsync(rascunho, processos, codecs, CorpoComAceiteSemVersao(), unitOfWork);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("aceites[0].versaoId", CodigosDeValidacao.Obrigatorio));
        rascunho.Formulario.VersaoFormularioId.Should().Be(fixada.Id);
        rascunho.Revisao.Should().Be(revisao);
        await unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Enviar com o grupo malformado e o aceite sem a versão devolve as duas recusas juntas")]
    public async Task Submeter_GrupoMalformadoEAceiteSemVersao_RecusaAsDuas()
    {
        (Inscricao rascunho, _, IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) = RascunhoComRetificacaoDivulgada();

        Result<ReciboDaInscricaoDto> resultado = await EnviarAsync(
            rascunho, processos, codecs, CorpoComGrupoMalformadoEAceiteSemVersao(), Substitute.For<IUnitOfWork>());

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("DEPENDENTES", InscricaoErrorCodes.GrupoMalFormado),
            ("aceites[0].versaoId", CodigosDeValidacao.Obrigatorio));
    }
}
