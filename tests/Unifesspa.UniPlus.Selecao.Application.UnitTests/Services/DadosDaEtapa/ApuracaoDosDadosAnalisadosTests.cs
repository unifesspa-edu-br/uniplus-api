namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa.CenarioDosDadosAnalisados;
using static Unifesspa.UniPlus.Testes.Compartilhado.ExigenciaDaEtapaDeTeste;

/// <summary>Os dados que a etapa analisa de uma inscrição enviada, com as respostas gravadas e na versão da configuração informada.</summary>
public sealed class ApuracaoDosDadosAnalisadosTests
{
    private readonly CenarioDosDadosAnalisados _cenario = new CenarioDosDadosAnalisados()
        .Responder(Cpf, PersonasDeTeste.FernandaDrumond.Valor).Responder(CorOuRaca, "PARDA").Responder(Deficiencia, "FISICA").Responder(Escola, "PUBLICA")
        .ComMembro("mae", "MAE", "1980-05-10").ComMembro("irmao", "IRMAO", "2015-05-10");

    [Fact(DisplayName = "A etapa analisa a modalidade da convocação e a resposta que o público dela cita, e só essa resposta é lida")]
    public async Task Publico_AbreModalidadeEResposta()
    {
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, ExibicaoDeTeste.QuandoTodas(
            (BancasDaChamadaDeTeste.ModalidadeDaConvocacao, Operador.Igual, "LB_PPI"), (CorOuRaca, Operador.Igual, "PARDA")), BancasDaChamadaDeTeste.Banca("banca", TipoDeBanca.Heteroidentificacao));

        DadosAnalisados analisados = await _cenario.ApurarAsync(_cenario.Publicar([etapa]), etapa);

        analisados.DoCandidato.Should().BeEquivalentTo([BancasDaChamadaDeTeste.ModalidadeDaConvocacao, CorOuRaca]);
        await LeuSoAsync([CorOuRaca]);
    }

    [Fact(DisplayName = "Na análise documental, de cada membro da família abrem o parentesco e a idade citados, e nunca o nome ou a data de nascimento")]
    public async Task Membro_AbreOCitado_SemADataDeNascimento()
    {
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, null, BancasDaChamadaDeTeste.Banca("banca", TipoDeBanca.AnaliseDocumental));
        Guid versao = _cenario.Publicar([etapa],
            PorMembro(Familia, etapa.Id, ClassificacaoDeProtecao.Pessoal, (CandidatoComoMembro.DadoParentesco, "MAE")),
            PorMembro(Familia, etapa.Id, ClassificacaoDeProtecao.Pessoal, (IdadeDoMembro.Idade, 11)));

        DadosAnalisados analisados = await _cenario.ApurarAsync(versao, etapa);

        analisados.DoCandidato.Should().BeEmpty();
        analisados.PorOcorrencia.Should().HaveCount(2);
        analisados.PorOcorrencia[(Familia, "mae")].Should().BeEquivalentTo([CandidatoComoMembro.DadoParentesco]);
        analisados.PorOcorrencia[(Familia, "irmao")].Should().BeEquivalentTo([IdadeDoMembro.Idade]);
        await LeuSoAsync([], CandidatoComoMembro.DadoParentesco, IdadeDoMembro.Nascimento, IdadeDoMembro.Idade);
    }

    [Fact(DisplayName = "As exigências são as da versão informada, e não as da versão em que a inscrição foi feita")]
    public async Task Versao_Informada_DecideAsExigencias()
    {
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, null, BancasDaChamadaDeTeste.Banca("banca", TipoDeBanca.Heteroidentificacao));
        Guid primeira = _cenario.Publicar([etapa], Exigir(etapa.Id, ClassificacaoDeProtecao.Sensivel, (Deficiencia, "FISICA")));
        Guid segunda = _cenario.Publicar([etapa], Exigir(etapa.Id, ClassificacaoDeProtecao.Pessoal, (Deficiencia, "FISICA"), (Escola, "PUBLICA")));

        (await _cenario.ApurarAsync(primeira, etapa)).DoCandidato.Should().BeEquivalentTo([Deficiencia]);
        (await _cenario.ApurarAsync(segunda, etapa)).DoCandidato.Should().BeEquivalentTo([Deficiencia, Escola]);
    }

    [Fact(DisplayName = "Da inscrição que não está enviada não se lê resposta e nenhum dado é analisado")]
    public async Task InscricaoNaoEnviada_NadaSeLe()
    {
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, ExibicaoDeTeste.Quando(Escola, Operador.Igual, "PUBLICA"), BancasDaChamadaDeTeste.Banca("banca", TipoDeBanca.Heteroidentificacao));
        _cenario.Situacao = SituacaoInscricao.Cancelada;

        (await _cenario.ApurarAsync(_cenario.Publicar([etapa]), etapa)).Should().BeSameAs(DadosAnalisados.Nenhum);

        await _cenario.Respostas.DidNotReceiveWithAnyArgs().LerAsync(default!, default!, default);
    }

    private Task<IReadOnlyList<RespostasLidas>> LeuSoAsync(string[] dados, params string[] doMembro) => _cenario.Respostas.Received(1).LerAsync(
        Arg.Any<IReadOnlyCollection<Guid>>(),
        Arg.Is<RespostasPedidas>(pedidas => pedidas.Dados.SetEquals(dados) && pedidas.SubitensPorGrupo.Values.SelectMany(static s => s).ToHashSet().SetEquals(doMembro)),
        Arg.Any<CancellationToken>());
}
