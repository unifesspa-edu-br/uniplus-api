mkdir -p test-results
export MSBUILDDISABLENODEREUSE=1
echo "== Selecao.IntegrationTests INTEIRO"; dotnet test tests/Unifesspa.UniPlus.Selecao.IntegrationTests/Unifesspa.UniPlus.Selecao.IntegrationTests.csproj -m:2 2>&1 | tee test-results/selecao-integracao.log | grep -E "Aprovado!|Com falha|Mensagem|Expected|but found" | head -40
echo FIM-DA-PROVA
