namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDoCalculoDaClassificacao;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.PessoasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.ProcessosDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

public sealed class ConferenciaDoCalculoNaPublicacaoTests
{
    private readonly CenarioDoCalculoNaPublicacao _cenario = new();

    [Theory(DisplayName = "Com o cálculo concluído e atualizado, a publicação leva o último cálculo do próprio item")]
    [InlineData(PapelDaPublicacaoPrevista.Preliminar)]
    [InlineData(PapelDaPublicacaoPrevista.Definitivo)]
    public async Task ConferirAsync_CalculoEmOrdem_LevaOCalculo(PapelDaPublicacaoPrevista papel)
    {
        _cenario.ComFase(papel, CenarioDoCalculoNaPublicacao.Banca("banca_um"));
        _cenario.ComUltimo(Registrar(Concluida(), numero: 3));

        CalculoNaPublicacaoConferido resultado = await ConferirAsync();

        resultado.Recusas.Should().BeEmpty();
        resultado.Calculo.Should().Be(new CalculoAPublicar(_cenario.Ultimo.Id, _cenario.Item));
    }

    [Fact(DisplayName = "Sem cálculo registrado, a publicação é recusada")]
    public async Task ConferirAsync_SemCalculo_Recusa()
    {
        _cenario.SemCalculo();

        await ExigirRecusasAsync(PublicacaoDoResultadoErrorCodes.CalculoAusente);
    }

    [Fact(DisplayName = "O cálculo anterior à retificação do edital é recusado, e a mensagem diz a causa")]
    public async Task ConferirAsync_EditalRetificado_Recusa()
    {
        _cenario.ComUltimo(_cenario.Ultimo with { VersaoConfiguracaoId = Guid.CreateVersion7() });

        CalculoNaPublicacaoConferido resultado = await ExigirRecusasAsync(PublicacaoDoResultadoErrorCodes.CalculoDesatualizado);

        resultado.Recusas[0].Error.Message.Should().Contain("O edital foi retificado depois do cálculo.");
    }

    [Fact(DisplayName = "O cálculo feito com outros dados é recusado")]
    public async Task ConferirAsync_DadosAlterados_Recusa()
    {
        _cenario.ComUltimo(_cenario.Ultimo with { ResumoDasEntradas = new string('f', 64) });

        await ExigirRecusasAsync(PublicacaoDoResultadoErrorCodes.CalculoDesatualizado);
    }

    [Fact(DisplayName = "Quando há pendência para calcular de novo, a recusa também diz qual é")]
    public async Task ConferirAsync_DadosComPendencia_InformaAsCausas()
    {
        _cenario.Instante = CenarioDoCalculoNaPublicacao.EmAndamento;

        CalculoNaPublicacaoConferido resultado = await ConferirAsync();

        Codigos(resultado).Should().HaveCountGreaterThan(1).And.StartWith(PublicacaoDoResultadoErrorCodes.CalculoDesatualizado);
        resultado.Calculo.Should().BeNull();
    }

    [Fact(DisplayName = "Sem a confirmação do fim da importação das notas que vale, a publicação é recusada, e a causa vem junto")]
    public async Task ConferirAsync_SemConfirmacaoDaImportacao_Recusa()
    {
        _cenario.ImportacaoConfirmada = false;

        await ExigirRecusasAsync(PublicacaoDoResultadoErrorCodes.CalculoDesatualizado,
            CalculoDaClassificacaoErrorCodes.ImportacaoDasNotasNaoConfirmada);
    }

    [Fact(DisplayName = "A publicação é recusada enquanto houver correção de recurso por aplicar")]
    public async Task ConferirAsync_ComCorrecaoDeRecursoPorAplicar_Recusa()
    {
        _cenario.CorrecoesPorAplicar = 1;

        await ExigirRecusasAsync(PublicacaoDoResultadoErrorCodes.CalculoDesatualizado,
            CalculoDaClassificacaoErrorCodes.CorrecaoDeRecursoPorAplicar);
    }

    [Fact(DisplayName = "O cálculo que parou num empate não pode ser publicado, e os pareceres não são lidos")]
    public async Task ConferirAsync_CalculoParadoNumEmpate_Recusa()
    {
        _cenario.ComUltimo(Registrar(Interrompida()));
        _cenario.ComParecerSobre([]);

        await ExigirRecusasAsync(PublicacaoDoResultadoErrorCodes.CalculoNaoChegouAoFim);
        await ExigirQueNaoLeuPareceresAsync();
    }

    [Fact(DisplayName = "O cálculo desatualizado que parou num empate é recusado pelas duas causas, sem ler os pareceres")]
    public async Task ConferirAsync_DesatualizadoEParado_RecusaPelasDuas()
    {
        _cenario.ComUltimo(Registrar(Interrompida()));
        _cenario.ComUltimo(_cenario.Ultimo with { VersaoConfiguracaoId = Guid.CreateVersion7() });
        _cenario.ComParecerSobre([]);

        await ExigirRecusasAsync(
            PublicacaoDoResultadoErrorCodes.CalculoDesatualizado, PublicacaoDoResultadoErrorCodes.CalculoNaoChegouAoFim);
        await ExigirQueNaoLeuPareceresAsync();
    }

    [Fact(DisplayName = "No cálculo desatualizado, a falta de parecer sai junto com a desatualização")]
    public async Task ConferirAsync_DesatualizadoSemParecer_RecusaPelasDuas()
    {
        _cenario.ComUltimo(_cenario.Ultimo with { VersaoConfiguracaoId = Guid.CreateVersion7() });
        _cenario.ComParecerSobre([]);

        await ExigirRecusasAsync(
            PublicacaoDoResultadoErrorCodes.CalculoDesatualizado, PublicacaoDoResultadoErrorCodes.InscricoesSemParecer);
    }

    [Fact(DisplayName = "O preliminar sem nenhum parecer é recusado, e a mensagem diz quantas inscrições faltam e onde conferir")]
    public async Task ConferirAsync_PreliminarSemNenhumParecer_Recusa()
    {
        CalculoDaClassificacao calculo = Registrar(Concluida(), numero: 2);
        _cenario.ComUltimo(calculo);
        _cenario.ComParecerSobre([]);

        (await ExigirFaltaDeParecerAsync()).Should().Be(Mensagem(calculo.Inscricoes.Count));
    }

    [Theory(DisplayName = "Com parecer só sobre parte das inscrições, a mensagem diz só quantas faltam")]
    [InlineData(1)]
    [InlineData(2)]
    public async Task ConferirAsync_PreliminarComParteDosPareceres_Recusa(int faltam)
    {
        CalculoDaClassificacao calculo = Registrar(Concluida(), numero: 2);
        _cenario.ComUltimo(calculo);
        _cenario.ComParecerSobre(calculo.Inscricoes.Skip(faltam));

        (await ExigirFaltaDeParecerAsync()).Should().Be(Mensagem(faltam));
    }

    [Fact(DisplayName = "Quem foi eliminado também precisa de parecer")]
    public async Task ConferirAsync_EliminadaSemParecer_Conta()
    {
        CalculoDaClassificacao calculo = Registrar(Concluida(), numero: 2);
        InscricaoNoCalculo eliminada = calculo.Inscricoes.Single(static inscricao => inscricao.InscricaoId == Identidade(SemEdicaoValida));
        eliminada.Sentido.Should().Be(SentidoDoMotivo.Desfavoravel);
        _cenario.ComUltimo(calculo);
        _cenario.ComParecerSobre(calculo.Inscricoes.Where(inscricao => inscricao != eliminada));

        (await ExigirFaltaDeParecerAsync()).Should().Be(Mensagem(1));
    }

    [Fact(DisplayName = "No item de uma etapa com a banca na etapa, o parecer também é exigido")]
    public async Task ConferirAsync_ItemEBancaDeEtapa_ExigeParecer()
    {
        _cenario.ComItemNaEtapa();
        CalculoDaClassificacao calculo = Registrar(Concluida(), numero: 2);
        _cenario.ComUltimo(calculo);
        _cenario.ComParecerSobre([]);

        (await ExigirFaltaDeParecerAsync()).Should().Be(Mensagem(calculo.Inscricoes.Count));
    }

    [Theory(DisplayName = "Sem banca avaliadora da classificação que avalie o item, o preliminar é publicado sem ler as inscrições")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConferirAsync_SemBancaDoItem_PublicaSemLer(bool haBancaNoutraFase)
    {
        _cenario.ComFase(PapelDaPublicacaoPrevista.Preliminar);
        if (haBancaNoutraFase)
            _cenario.OutraFase = FaseDoResultado(
                PapelDaPublicacaoPrevista.Definitivo, TipoMotivoDeDecisao.Classificacao, CenarioDoCalculoNaPublicacao.Banca("banca_um"));
        _cenario.ComUltimo(Registrar(Concluida(), numero: 3));
        _cenario.ComParecerSobre([]);

        CalculoNaPublicacaoConferido resultado = await ConferirAsync();

        resultado.Recusas.Should().BeEmpty();
        resultado.Calculo.Should().Be(new CalculoAPublicar(_cenario.Ultimo.Id, _cenario.Item));
        await ExigirQueNaoLeuPareceresAsync();
    }

    [Fact(DisplayName = "Com uma banca sem filtro de modalidades, ninguém fica fora e as modalidades não são lidas")]
    public async Task ConferirAsync_UmaBancaSemFiltro_NinguemFicaFora()
    {
        BancaRequerida comFiltro = CenarioDoCalculoNaPublicacao.Banca("banca_um");
        _cenario.ComFase(PapelDaPublicacaoPrevista.Preliminar, comFiltro, CenarioDoCalculoNaPublicacao.Banca("banca_dois"));
        _cenario.ComFiltro(comFiltro, "LB_Q");
        CalculoDaClassificacao calculo = Registrar(Concluida(), numero: 2);
        _cenario.ComUltimo(calculo);
        _cenario.ComParecerSobre([]);

        (await ExigirFaltaDeParecerAsync()).Should().Be(Mensagem(calculo.Inscricoes.Count));
        await _cenario.Comprovantes.DidNotReceiveWithAnyArgs().ObterModalidadesDoComprovanteMaisRecenteAsync(default!, default);
    }

    [Fact(DisplayName = "Com filtro em todas as bancas, as que nenhuma atende continuam contadas e saem separadas, com uma leitura só")]
    public async Task ConferirAsync_ForaDeTodasAsBancas_SaemSeparadas()
    {
        BancaRequerida primeira = CenarioDoCalculoNaPublicacao.Banca("banca_um");
        BancaRequerida segunda = CenarioDoCalculoNaPublicacao.Banca("banca_dois");
        _cenario.ComFase(PapelDaPublicacaoPrevista.Preliminar, primeira, segunda);
        _cenario.ComFiltro(primeira, "LI_EP");
        _cenario.ComFiltro(segunda, "LB_Q");
        _cenario.ComModalidades(static id => id == Identidade(Leandro) || id == Identidade(Fernanda) ? "AC" : id == Identidade(Helena) ? "LB_Q" : "LI_EP");
        CalculoDaClassificacao calculo = Registrar(Concluida(), numero: 2);
        _cenario.ComUltimo(calculo);
        _cenario.ComParecerSobre([]);

        (await ExigirFaltaDeParecerAsync()).Should().Be(Mensagem(calculo.Inscricoes.Count)
            + " Dessas, as que nenhuma banca atende: 2. Corrija, por retificação, as modalidades que as bancas atendem.");
        await ExigirUmaLeituraDeCadaAsync();
    }

    [Fact(DisplayName = "O cálculo sem nenhuma inscrição é publicado, porque não há de quem dar parecer")]
    public async Task ConferirAsync_CalculoSemInscricoes_Publica()
    {
        _cenario.ComUltimo(Registrar(Concluida(), numero: 2));
        _cenario.InscricoesNoCalculo.ListarAsync(_cenario.Ultimo.Id, null, Arg.Any<CancellationToken>()).Returns([]);
        _cenario.ComParecerSobre([]);

        CalculoNaPublicacaoConferido resultado = await ConferirAsync();

        resultado.Recusas.Should().BeEmpty();
        resultado.Calculo.Should().Be(new CalculoAPublicar(_cenario.Ultimo.Id, _cenario.Item));
    }

    [Fact(DisplayName = "O parecer dado num cálculo anterior não vale para o novo")]
    public async Task ConferirAsync_PareceresDoCalculoAnterior_Recusa()
    {
        _cenario.ComUltimo(Registrar(Concluida(), numero: 3));
        _cenario.ComParecerSobre(Registrar(Concluida(), numero: 2).Inscricoes);

        await ExigirFaltaDeParecerAsync();
    }

    [Fact(DisplayName = "O definitivo sem nenhum parecer é publicado, sem ler as inscrições nem os pareceres")]
    public async Task ConferirAsync_DefinitivoSemParecer_PublicaSemLerPareceres()
    {
        _cenario.ComFase(PapelDaPublicacaoPrevista.Definitivo, CenarioDoCalculoNaPublicacao.Banca("banca_um"));
        _cenario.ComUltimo(Registrar(Concluida(), numero: 3));
        _cenario.ComParecerSobre([]);

        CalculoNaPublicacaoConferido resultado = await ConferirAsync();

        resultado.Recusas.Should().BeEmpty();
        resultado.Calculo.Should().Be(new CalculoAPublicar(_cenario.Ultimo.Id, _cenario.Item));
        await ExigirQueNaoLeuPareceresAsync();
    }

    [Fact(DisplayName = "O fuso que não se resolve impede a publicação, e a causa é a dele")]
    public async Task ConferirAsync_ComparacaoFalha_Recusa()
    {
        _cenario.ComFuso(Result<TimeZoneInfo>.Failure(new("uniplus.teste.fuso", "Fuso não encontrado.")));

        await ExigirRecusasAsync("uniplus.teste.fuso");
        await ExigirQueNaoLeuPareceresAsync();
    }

    [Fact(DisplayName = "Sem a declaração de como preencher as vagas, a publicação é recusada sem procurar o cálculo")]
    public async Task ConferirAsync_SemPreenchimento_Recusa()
    {
        _cenario.Vagas = CenarioDoCalculoNaPublicacao.SemOrdemDeOcupacao;

        await ExigirRecusasAsync(PreenchimentoDasVagasErrorCodes.PreenchimentoNaoDeclarado);
        await ExigirQueNaoProcurouOCalculoAsync();
    }

    [Fact(DisplayName = "A classificação que vem de fora do sistema é publicada sem cálculo")]
    public async Task ConferirAsync_ClassificacaoImportada_NaoExigeCalculo()
    {
        _cenario.Avaliacao = Importada;
        _cenario.SemCalculo();

        (await ConferirAsync()).Should().Be(CalculoNaPublicacaoConferido.NaoExigidoPeloItem);
        await ExigirQueNaoProcurouOCalculoAsync();
        await ExigirQueNaoLeuPareceresAsync();
    }

    [Fact(DisplayName = "Outra recusa do item, como a do prazo de recurso, não esconde a falta de parecer")]
    public async Task ConferirAsync_OutraRecusaDoItem_ConfereOCalculo()
    {
        _cenario.ComParecerSobre([]);

        CalculoNaPublicacaoConferido resultado = await ConferirAsync(itemRecusado: true);

        Codigos(resultado).Should().Equal(PublicacaoDoResultadoErrorCodes.InscricoesSemParecer);
    }

    [Theory(DisplayName = "A correção e a publicação recusada no ciclo não conferem o cálculo")]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task ConferirAsync_CorrecaoOuPublicacaoRecusadaNoCiclo_NaoConfere(bool correcao, bool noCiclo)
    {
        _cenario.SemCalculo();

        CalculoNaPublicacaoConferido resultado = await ConferirAsync(correcao ? Guid.CreateVersion7() : null, itemRecusado: noCiclo, noCiclo);

        resultado.Should().Be(CalculoNaPublicacaoConferido.SemCalculo);
        await ExigirQueNaoProcurouOCalculoAsync();
        await ExigirQueNaoLeuPareceresAsync();
    }

    [Fact(DisplayName = "Na publicação recusada no ciclo, com o documento informado, o item que não exige cálculo é dito assim")]
    public async Task ConferirAsync_RecusadaNoCicloComDocumento_NaoExige()
    {
        _cenario.Avaliacao = Importada;

        (await ConferirAsync(noCiclo: true, informaODocumento: true)).Should().Be(CalculoNaPublicacaoConferido.NaoExigidoPeloItem);
        await ExigirQueNaoProcurouOCalculoAsync();
    }

    [Theory(DisplayName = "Na publicação recusada no ciclo que exige cálculo ou tem a configuração recusada, com o documento informado, nada se acrescenta")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConferirAsync_RecusadaNoCicloComDocumento_SemRecusasNovas(bool semPreenchimento)
    {
        if (semPreenchimento) _cenario.Vagas = CenarioDoCalculoNaPublicacao.SemOrdemDeOcupacao;

        (await ConferirAsync(noCiclo: true, informaODocumento: true)).Should().Be(CalculoNaPublicacaoConferido.SemCalculo);
        await ExigirQueNaoProcurouOCalculoAsync();
    }

    [Fact(DisplayName = "Na publicação recusada no ciclo, sem o documento informado, a exigência do cálculo não é apurada")]
    public async Task ConferirAsync_RecusadaNoCicloSemDocumento_NaoApuraAExigencia()
    {
        // Numa versão sem a classificação, apurar a exigência lança exceção.
        _cenario.Avaliacao = new AvaliacaoDeclarada([], [], classificacao: null);

        (await ConferirAsync(noCiclo: true)).Should().Be(CalculoNaPublicacaoConferido.SemCalculo);
    }

    [Fact(DisplayName = "Sem o item lido, porque o processo foi recusado, não há o que conferir")]
    public async Task ConferirAsync_ItemNaoLido_NaoConfere() =>
        (await _cenario.Conferencia().ConferirAsync(
            Pedido(null), ProdutoDoEditalConferido.NaoConsultado, informaODocumento: true, CancellationToken.None))
            .Should().Be(CalculoNaPublicacaoConferido.SemCalculo);

    private async Task<CalculoNaPublicacaoConferido> ExigirRecusasAsync(params string[] codigos)
    {
        CalculoNaPublicacaoConferido resultado = await ConferirAsync();

        Codigos(resultado).Should().Equal(codigos);
        resultado.Calculo.Should().BeNull();
        return resultado;
    }

    // Quando só faltam pareceres, o cálculo é o atual e vem na resposta, para o documento do resultado.
    private async Task<string> ExigirFaltaDeParecerAsync()
    {
        CalculoNaPublicacaoConferido resultado = await ConferirAsync();

        Codigos(resultado).Should().Equal(PublicacaoDoResultadoErrorCodes.InscricoesSemParecer);
        resultado.Calculo.Should().Be(new CalculoAPublicar(_cenario.Ultimo.Id, _cenario.Item));
        return resultado.Recusas[0].Error.Message;
    }

    private static string Mensagem(int semParecer) =>
        "O resultado preliminar não pode ser publicado: faltam pareceres da banca avaliadora da classificação. "
        + $"Inscrições sem parecer sobre o cálculo atual: {semParecer}. Quem integra a banca confere as pendentes na consulta "
        + "dos pareceres da classificação, com o filtro das que ainda precisam de parecer.";

    private async Task ExigirUmaLeituraDeCadaAsync()
    {
        await _cenario.Ultimos.ReceivedWithAnyArgs(1).LerAsync(default!, default);
        await _cenario.InscricoesNoCalculo.ReceivedWithAnyArgs(1).ListarAsync(default, default, default);
        await _cenario.Pareceres.ReceivedWithAnyArgs(1).ListarAvaliadasAsync(default!, default, default);
        await _cenario.Comprovantes.ReceivedWithAnyArgs(1).ObterModalidadesDoComprovanteMaisRecenteAsync(default!, default);
    }

    private async Task ExigirQueNaoProcurouOCalculoAsync() => await _cenario.Ultimos.DidNotReceiveWithAnyArgs().LerAsync(default!, default);

    private async Task ExigirQueNaoLeuPareceresAsync()
    {
        await _cenario.InscricoesNoCalculo.DidNotReceiveWithAnyArgs().ListarAsync(default, default, default);
        await _cenario.Pareceres.DidNotReceiveWithAnyArgs().ListarAvaliadasAsync(default!, default, default);
    }

    private static IEnumerable<string> Codigos(CalculoNaPublicacaoConferido resultado) => resultado.Recusas.Select(static recusa => recusa.Error.Code);

    private Task<CalculoNaPublicacaoConferido> ConferirAsync(
        Guid? corrige = null, bool itemRecusado = false, bool noCiclo = false, bool informaODocumento = false)
    {
        FieldError[] doItem = itemRecusado ? [new(null, new DomainError("uniplus.teste.item_recusado", "Item recusado."))] : [];
        return _cenario.Conferencia().ConferirAsync(
            Pedido(corrige), new(doItem, [], []) { Declarado = _cenario.Declarado(), PublicacaoNoCicloRecusada = noCiclo },
            informaODocumento, CancellationToken.None);
    }

    private PedidoDoAtoConferido Pedido(Guid? corrige)
    {
        PublicarProdutoDoEditalCommand comando = new(Processo, _cenario.ProdutoId, "5/2027", new DateOnly(2027, 1, 20), "Diretor do CEPS", Guid.CreateVersion7(),
            AtoCorrigidoId: corrige, MotivoDaCorrecao: corrige is null ? null : "Erro de digitação");
        EstadoDoPedidoConferido estado = new(null!, new InstanteDoComando(_cenario.Instante, new DateOnly(2027, 1, 20)));
        return new(comando, PedidoDoAtoDoProcesso.De(comando, []), estado, [], ResultadoDosDocumentos.NaoLido);
    }
}
